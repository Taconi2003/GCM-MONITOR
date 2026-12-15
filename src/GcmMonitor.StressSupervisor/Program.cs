using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization;
using GcmMonitor.Core;
using GcmMonitor.Execution;
using GcmMonitor.StressSupervisor;

if (!OperatingSystem.IsWindows()) return 2;
// Filho de prova deliberadamente ocioso; não contém gerador de carga ou acesso a sensores/drivers.
if (args is ["--idle-probe"])
{
    await Task.Delay(TimeSpan.FromMilliseconds(SafetyProbeProtocol.MaximumDurationMilliseconds + 15000));
    return 0;
}
if (args.Length != 9 || args[0] != "--safety-probe" || args[1] != "--pipe" || args[3] != "--session" ||
    args[5] != "--controller" || args[7] != "--controller-start" ||
    !args[2].StartsWith("gcm-safety-probe-", StringComparison.Ordinal) || !Guid.TryParseExact(args[2][17..], "N", out _) ||
    !Guid.TryParse(args[4], out var sessionId) || sessionId == Guid.Empty ||
    !int.TryParse(args[6], NumberStyles.None, CultureInfo.InvariantCulture, out int controllerPid) || controllerPid <= 0 ||
    !long.TryParse(args[8], NumberStyles.None, CultureInfo.InvariantCulture, out long controllerStart))
{
    Console.Error.WriteLine(string.Join(" ", StressReleasePolicy.Evaluate(true, DateTimeOffset.UtcNow).Reasons));
    return 3;
}

using var lifetime = new CancellationTokenSource(TimeSpan.FromMilliseconds(SafetyProbeProtocol.MaximumDurationMilliseconds + 35000));
using var pipe = new NamedPipeClientStream(".", args[2], PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
OwnedProcessJob? worker = null;
WindowsSafetyObservation? environment = null;
WindowsSafetySignal? windowsSignal = null;
SafetyStopReason? reason = null;
long sequence = 0;
EngineChannel? channel = null;
Task? runningNotice = null;
double? workerExitMilliseconds = null;
try
{
    await pipe.ConnectAsync(5000, lifetime.Token);
    LocalPipePeer.ValidateServer(pipe.SafePipeHandle, controllerPid, DateTimeOffset.FromFileTime(controllerStart));
    channel = new(pipe, SafetyProbeProtocol.MaximumBytes, new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow });
    SafetyProbeStart start;
    using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token))
    {
        // Orçamento de inicialização antes de criar o filho. O heartbeat começa após Resume.
        handshake.CancelAfter(TimeSpan.FromSeconds(8));
        start = await channel.ReadAsync<SafetyProbeStart>(handshake.Token);
    }
    SafetyProbeProtocol.Validate(start.Version, start.SessionId, sessionId, start.Nonce, start.Nonce);
    if (start.Purpose != SafetyProbeProtocol.Purpose || start.DurationMilliseconds is < 100 or > SafetyProbeProtocol.MaximumDurationMilliseconds || !start.Nonce.All(Uri.IsHexDigit))
        throw new InvalidDataException("Prova aceita somente contenção ociosa, com duração interna limitada.");
    var thermal = start.InitialThermalFixture is { } initial ? new IdleThermalWatch(sessionId, initial, Stopwatch.GetTimestamp()) : null;
    if (start.CriticalFixtureCelsius is { } critical &&
        (!double.IsFinite(critical) || thermal is null || start.InitialThermalFixture!.Frame.Sensors.Any(s => s.Celsius >= critical)))
        throw new InvalidDataException("Condição crítica inicial ou limiar inválido na prova ociosa.");
    if (start.ObserveWindows)
    {
        try
        {
            environment = new WindowsSafetyObservation();
            await Task.WhenAny(environment.InitialPower, environment.Signal).WaitAsync(TimeSpan.FromSeconds(2), lifetime.Token);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or EntryPointNotFoundException or DllNotFoundException or TimeoutException)
        { reason = SafetyStopReason.EnvironmentUnavailable; throw new InvalidOperationException("Observação do Windows indisponível.", ex); }
    }
    SafetyStopReason? WindowsSignal()
    {
        if (environment?.CurrentSignal is not { } observed) return null;
        windowsSignal = observed;
        return observed.Reason;
    }
    SafetyStopReason? StartupStop() => WindowsSignal() ??
        (thermal?.DeadlineFrom(Stopwatch.GetTimestamp()) <= TimeSpan.Zero ? SafetyStopReason.SensorLost : null);
    reason = StartupStop();
    if (reason is null)
    {
        worker = OwnedProcessJob.CreateSuspended(Environment.ProcessPath!, ["--idle-probe"]);
        reason = StartupStop();
        if (reason is null)
        {
            if (environment is null) worker.Resume();
            else environment.ResumeUnlessSignaled(worker);
            reason = WindowsSignal();
        }
    }
    long runStarted = Stopwatch.GetTimestamp();
    var lastHeartbeat = TimeSpan.Zero;
    var duration = TimeSpan.FromMilliseconds(start.DurationMilliseconds);
    (TimeSpan Due, SafetyStopReason Reason) NextDeadline()
    {
        var heartbeatDue = lastHeartbeat + SafetyProbeProtocol.HeartbeatTimeout;
        var deadline = duration <= heartbeatDue ? (duration, SafetyStopReason.DurationCompleted) : (heartbeatDue, SafetyStopReason.HeartbeatLost);
        var thermalDue = thermal?.DeadlineFrom(runStarted);
        return thermalDue is { } due && due <= deadline.Item1 ? (due, SafetyStopReason.SensorLost) : deadline;
    }
    async Task Send(string state, SafetyStopReason? stopped = null)
    {
        using var writeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await channel.WriteAsync(new SafetyProbeEvent(SafetyProbeProtocol.Version, sessionId, ++sequence, state,
            worker?.ProcessId, worker?.StartedAt, stopped, WindowsObservationEnabled: environment is not null,
            WindowsSignalObserved: windowsSignal.HasValue, WorkerExitMilliseconds: workerExitMilliseconds,
            WindowsCallbackObserved: windowsSignal?.Callback == true, WindowsSuspension: windowsSignal?.Suspension,
            WindowsTiming: windowsSignal?.Timing), writeTimeout.Token);
    }
    // A espera de leitura pelo controlador não pode bloquear os prazos do filho.
    if (reason is null) runningNotice = Send("IdleProbeRunning");
    long lastCommand = 0;
    while (reason is null)
    {
        if ((reason = WindowsSignal()) is not null) break;
        if (worker!.HasExited) { reason = WindowsSignal() ?? SafetyStopReason.WorkerExited; break; }
        var deadline = NextDeadline();
        var remaining = deadline.Due - Stopwatch.GetElapsedTime(runStarted);
        if (remaining <= TimeSpan.Zero) { reason = deadline.Reason; break; }
        using var receive = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        receive.CancelAfter(remaining);
        try
        {
            var pending = channel.ReadAsync<SafetyProbeCommand>(receive.Token);
            if (environment is not null && await Task.WhenAny(pending, environment.Signal) == environment.Signal)
            {
                reason = WindowsSignal();
                await receive.CancelAsync();
                try { await pending; } catch (Exception ex) when (ex is IOException or JsonException or OperationCanceledException) { }
                break;
            }
            var command = await pending;
            long received = Stopwatch.GetTimestamp();
            if ((reason = WindowsSignal()) is not null) break;
            // A renovação só vale se a mensagem inteira chegou antes do prazo.
            var elapsed = Stopwatch.GetElapsedTime(runStarted, received);
            if (elapsed >= deadline.Due) { reason = deadline.Reason; break; }
            SafetyProbeProtocol.Validate(command.Version, command.SessionId, sessionId, command.Nonce, start.Nonce);
            if (command.Sequence != lastCommand + 1) throw new InvalidDataException("Sequência de comando inválida.");
            lastCommand = command.Sequence;
            if (command.Command == "thermal-fixture")
            {
                if (thermal is null || command.ThermalFixture is null) throw new InvalidDataException("Fixture térmica não negociada.");
                if (!thermal.Observe(command.ThermalFixture, received)) reason = SafetyStopReason.SensorLost;
                else if (start.CriticalFixtureCelsius is { } limit && command.ThermalFixture.Frame.Sensors.Any(s => s.Celsius >= limit))
                    reason = SafetyStopReason.CriticalTemperature;
                continue;
            }
            if (command.ThermalFixture is not null) throw new InvalidDataException("Payload térmico fora da operação permitida.");
            reason = command.Command switch
            {
                "heartbeat" => null,
                "stop" => SafetyStopReason.UserStopped,
                "cancel" => SafetyStopReason.Cancelled,
                "sensor-lost" => SafetyStopReason.SensorLost,
                "suspend" => SafetyStopReason.Suspended,
                "power-changed" => SafetyStopReason.PowerChanged,
                "persistence-failed" => SafetyStopReason.PersistenceFailed,
                _ => throw new InvalidDataException("Comando não permitido na prova de contenção.")
            };
            if (command.Command == "heartbeat") lastHeartbeat = elapsed;
        }
        catch (OperationCanceledException) when (receive.IsCancellationRequested)
        {
            reason = WindowsSignal() ?? (worker.HasExited ? SafetyStopReason.WorkerExited :
                lifetime.IsCancellationRequested ? SafetyStopReason.SupervisorFailed :
                deadline.Reason);
        }
    }
    if (worker is not null)
    {
        await worker.StopAsync();
        workerExitMilliseconds = Stopwatch.GetElapsedTime(runStarted).TotalMilliseconds;
    }
    if (runningNotice is not null) await runningNotice;
    await Send("IdleProbeStopped", reason);
    return 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or OperationCanceledException or
    System.ComponentModel.Win32Exception or ArgumentException or InvalidOperationException)
{
    reason ??= ex is InvalidDataException or JsonException ? SafetyStopReason.InvalidProtocol :
        ex is IOException ? SafetyStopReason.ControllerDisconnected : SafetyStopReason.SupervisorFailed;
    if (worker is not null) await worker.StopAsync();
    if (runningNotice is not null)
    {
        try { await runningNotice; }
        catch (Exception writeError) when (writeError is IOException or OperationCanceledException or ObjectDisposedException)
        { channel = null; }
    }
    if (channel is not null && pipe.IsConnected)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await channel.WriteAsync(new SafetyProbeEvent(SafetyProbeProtocol.Version, sessionId, ++sequence,
                "IdleProbeStopped", worker?.ProcessId, worker?.StartedAt, reason, WindowsObservationEnabled: environment is not null,
                WindowsSignalObserved: windowsSignal.HasValue, WindowsCallbackObserved: windowsSignal?.Callback == true,
                WindowsSuspension: windowsSignal?.Suspension, WindowsTiming: windowsSignal?.Timing), timeout.Token);
        }
        catch (Exception writeError) when (writeError is IOException or OperationCanceledException or ObjectDisposedException) { }
    }
    Console.Error.WriteLine("Prova ociosa encerrada: " + reason + ". Nenhuma carga de CPU executada.");
    return 2;
}
finally
{
    try
    {
        environment?.DetachWorker();
        worker?.Dispose();
    }
    finally { if (environment is not null) await environment.DisposeAsync(); }
}
