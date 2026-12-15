param(
    [Parameter(Mandatory)]
    [ValidateSet('PowerChanged', 'Suspended', 'DurationCompleted')]
    [string]$Expected,
    [switch]$ShowReadyNotice
)

$ErrorActionPreference = 'Stop'
if ($ShowReadyNotice) {
    Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
public static class GcmReadyNotice
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int MessageBoxW(nint owner, string text, string caption, uint type);
}
'@
}
$repo = Split-Path -Parent $PSScriptRoot
$relativeRun = '.artifacts/validation/windows-observation-' + [Guid]::NewGuid().ToString('N')
$run = Join-Path $repo $relativeRun
[IO.Directory]::CreateDirectory($run) | Out-Null
$dotnet = Join-Path $repo '.tools/dotnet/dotnet.exe'
if (!(Test-Path -LiteralPath $dotnet)) { $dotnet = (Get-Command dotnet).Source }
$environment = @{
    DOTNET_ROOT = Split-Path -Parent $dotnet
    DOTNET_CLI_HOME = Join-Path $repo '.tools/home'
    NUGET_PACKAGES = Join-Path $repo '.tools/nuget'
    GCM_WINDOWS_SIGNAL_EXPECTED = $Expected
    GCM_WINDOWS_SIGNAL_OUTPUT = $run
}
$arguments = @('test', 'tests/GcmMonitor.IntegrationTests', '-c', 'Release', '--no-build', '--no-restore',
    '--filter', 'FullyQualifiedName~RequestedWindowsEventStopsOnlyTheOwnedIdleWorker',
    '--logger', 'trx;LogFileName=windows-observation.trx', '--results-directory', $relativeRun)
$stdout = Join-Path $run 'output.log'
$stderr = Join-Path $run 'error.log'
$marker = Join-Path $run 'ready'
Write-Host 'Preparando a prova ociosa. Aguarde a confirmação antes de interagir com o notebook.'
$test = Start-Process -FilePath $dotnet -ArgumentList $arguments -Environment $environment -WorkingDirectory $repo `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr -WindowStyle Hidden -PassThru
try {
    while (!$test.HasExited -and !(Test-Path -LiteralPath $marker)) { Start-Sleep -Milliseconds 150 }
    if (!$test.HasExited -and (Test-Path -LiteralPath $marker)) {
        $instruction = switch ($Expected) {
            'PowerChanged' { 'Prova pronta. Troque agora a alimentação entre tomada e bateria.' }
            'Suspended' { 'Prova pronta. Use Suspender no menu do Windows e depois retome a sessão.' }
            'DurationCompleted' { 'Prova pronta. Aguarde o término em estado estável.' }
        }
        Write-Host $instruction
        if ($ShowReadyNotice -and $Expected -ne 'DurationCompleted') {
            $message = $instruction + "`n`nClique em OK e faça a ação dentro dos próximos 60 segundos."
            if ($Expected -eq 'Suspended') { $message += "`nAcorde o notebook após cerca de 30 segundos." }
            $null = [GcmReadyNotice]::MessageBoxW(0, $message, 'GCM Monitor - prova ociosa pronta', 0x50040)
        }
    }
    $test.WaitForExit()
    Get-Content -LiteralPath $stdout | Write-Host
    Write-Host "Evidências locais em $run"
    $result = Join-Path $run 'result.json'
    if (Test-Path -LiteralPath $result) { Get-Content -LiteralPath $result -Raw }
    if ($test.ExitCode -ne 0 -or !(Test-Path -LiteralPath $result)) { throw 'A prova não confirmou o resultado esperado.' }
    $evidence = Get-Content -LiteralPath $result -Raw | ConvertFrom-Json
    if ($evidence.Passed -ne $true -or $evidence.LoadExecuted -ne $false) { throw 'A evidência não confirma a prova ociosa.' }
}
finally { $test.Dispose() }
