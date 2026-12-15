# Revalidação da prévia 7 em 14 de dezembro de 2026

Rodada executada no notebook de laboratório, Windows 11 x64 build 26300, em bateria.
Código de referência `453ce8b`, branch `codex/validacao-frescor-termico`.
As evidências anteriores foram produzidas na build 26200. O escopo desta rodada é a
recompilação, a suíte automatizada, a publicação Windows e a validação passiva curta.

## Compilação e suíte

- Restore com versões travadas concluído. A solução Release compilou com zero avisos e erros,
  usando SDK 10.0.403 e runtime 10.0.14 já disponíveis no projeto.
- Passaram 110 testes unitários e 68 testes de integração. Sete casos opt-in ficaram fora da
  suíte rápida. As provas de eventos nativos, instalação e coleta prolongada têm execução própria.
- A renderização das cinco telas passou nos tamanhos previstos, incluindo o card de monitoramento
  passivo em escala de 150% e os cenários térmicos sintéticos. Foram produzidos 33 PNGs e um PDF
  demonstrativo em `.artifacts/ui/preview.7/`. A captura Início foi inspecionada visualmente.
- TRX da suíte em `.artifacts/TestResults/`, com prefixo de data `2026-12-14_20_13_08`.

## Pacote Windows e instalação

O instalador self-contained foi produzido pelo roteiro existente, com runtime 10.0.14 e
Inno Setup 7.1.1. A publicação padrão foi conferida quanto à exclusão dos componentes térmicos
e do supervisor de laboratório.

- Pacote local em
  `.artifacts/installer/1.0.0-preview.7-e875d39b8ae84842b0e7c4424fca49da/GCMMonitor-Setup.exe`.
- SHA-256 `D0D1637C4618B8B4F6FB2A138DC0E7A484903303ECFBA165F77C8DD35BC9F31C`.
- A variante isolada do instalador passou na atualização da prévia 6 para a 7, reutilizando o
  diretório instalado e preservando Histórico, preferências e PDF. Os três testes opt-in
  verificaram criação de dados na prévia anterior, reabertura e coleta na atualizada e uso do
  runtime incluído. A remoção seletiva preservou PDF externo, arquivo desconhecido e junção.
- Evidências da instalação em
  `.artifacts/installer/upgrade-513070aebc5444c3b4f85f026fbf2ee5/`.

## Supervisor ocioso

A prova com a observação nativa do Windows ligada e alimentação estável passou no protocolo 6.
O filho ocioso encerrou em 4,017 s pelo prazo configurado. A evidência confirmou sua saída antes
da resposta terminal. Resultado em
`.artifacts/validation/windows-observation-c14cde417077451fb3e47c6bc84ad3a1/`.

## Coleta passiva com o motor publicado

A sessão de cinco minutos com os onze módulos passou no motor recém-publicado. Ela rodou em
bateria e banco temporário, em paralelo com a prova do instalador isolado e a prova ociosa.

| Medida | Resultado |
| --- | ---: |
| Tempo observado | 300,42 s |
| Medições persistidas | 3.742 |
| Registros reabertos | 451 |
| Atualizações do motor | 702 |
| Maior snapshot | 512 amostras |
| Maior intervalo entre leituras válidas de RAM | 7,24 s |
| Pico amostrado de memória privada do motor | 35,93 MiB |
| Tamanho final da base | 2,38 MiB |
| Integridade do SQLite | `quick_check` igual a `ok` |
| PDF exportado e reaberto | 12 páginas |

CPU, RAM, dispositivos e energia concluíram com dados completos. Os demais módulos ficaram
parciais, com suas limitações preservadas. O banco e o PDF desse teste foram temporários.
Resumo e TRX em `.artifacts/validation/notebook-06cdb99aba4f4d5893cf9b3ef6c66736/`.

Ao todo, foram aprovadas 183 execuções nesta rodada, somando 178 da suíte, três do instalador,
uma da observação ambiental estável e uma da coleta passiva. As capturas produzidas pela suíte
usam dados demonstrativos. O pacote é uma prévia local com assinatura digital de produto pendente.

## Roteiro da prova presencial

As transições físicas de energia e suspensão com o supervisor atual têm ensaios próprios.
O estresse físico está bloqueado. O canal de temperatura direta exige o procedimento local de
consentimento e confirmação do Windows. A qualificação da proteção térmica segue pendente.

A prova usa `scripts/validate-windows-observation.ps1 -Expected Suspended` com filho
ocioso. O técnico suspende após a prontidão e depois acorda o notebook. A análise cruza o aviso,
o pedido de parada e a saída confirmada com os eventos de energia e a fase `Sleep`.

## Prova presencial do supervisor em bateria

Às 22h57 de 14 de dezembro de 2026, o roteiro `Suspended` passou no notebook em bateria,
Windows build 26300, com o protocolo 6. O supervisor registrou a notificação `Entering`, aceitou
o pedido direto de parada e confirmou a saída do filho ocioso. O TRX aprovou uma execução.

| Marco | Horário local ou intervalo |
| --- | ---: |
| Aviso de suspensão recebido | 22h57min08,2072173s |
| Pedido direto de parada | 22h57min08,2078813s |
| Saída do filho registrada pelo kernel | 22h57min08,2126696s |
| Entrada em `Sleep` pelo evento 566 | 22h57min08,2202969s |
| Pedido após o aviso | 0,664 ms |
| Saída após o aviso | 5,4523 ms |
| Saída antes de `Sleep`, por correlação com o evento 566 | 7,6273 ms |
| Duração de `Sleep` no SleepStudy | 25,45481 s |

O Windows passou por uma sessão anterior de `Screen Off` que terminou com o motivo
`Restricted Standby Battery Drain Budget Exceeded`. A sessão seguinte, identificada por 3,
entrou na fase `Sleep` 4. A correlação usa a entrada e a saída dessa mesma fase, confirmada
pelo SleepStudy com alimentação em bateria. O relatório foi gerado após confirmação do Windows.

A saída do filho antecedeu `Sleep` nesta tentativa. A margem observada é de poucos
milissegundos e ainda exige repetição na bateria e prova na tomada. A confirmação terminal
chegou ao controlador após o retorno do Windows. O horário do kernel foi usado para medir a
saída do filho. O campo `WorkerExitMilliseconds` do roteiro inclui essa espera pela retomada.
O supervisor concluiu o ensaio e encerrou. A qualificação térmica e a matriz completa de carga
seguem pendentes.

Resultado, TRX, eventos selecionados, cronologia agregada e SleepStudy privado ficam em
`.artifacts/validation/windows-observation-751144af9ea845229b7cdeade563612a/`.

## Repetições e coordenação da intervenção

Duas tentativas seguintes terminaram pelo prazo de 15 s com `DurationCompleted`. Na primeira,
o teste só ficou pronto após a retomada. Na segunda, o processo terminou às 23h05min52,105s
e o Windows iniciou a suspensão às 23h06min14s. Os dois TRX recusaram a aprovação do cenário
`Suspended`. As evidências ficam em
`.artifacts/validation/windows-observation-0ba2fbf745ee4cdcb2feffb088255484/` e
`.artifacts/validation/windows-observation-528705fd89ee4d5e9e9946d4b8d20c10/`.

O roteiro ganhou a opção `-ShowReadyNotice`, que apresenta um aviso local assim que o
supervisor confirma prontidão. O protocolo 7 amplia para 60 s o prazo máximo da prova ociosa
e adapta os limites de vida do auxiliar e de espera do teste. Um caso de regressão exige que
um pedido acima desse máximo seja recusado antes da criação do filho. A mudança atende à
coordenação manual do laboratório. O watchdog de heartbeat continua com prazo de três segundos,
e a idade da consulta sintética mantém o orçamento de seis segundos. O bloqueio de carga real
continua explícito no produto.

A solução foi recompilada com zero avisos e erros. Passaram 110 testes unitários e 69 de
integração, com sete casos opt-in fora da suíte rápida. O novo caso de limite aprovou a recusa
de um pedido de 60.001 ms. TRX da suíte com horário local `23_08_43` e `23_08_45` em
`.artifacts/TestResults/`.

A repetição física com o protocolo 7 passou em bateria. O aviso de prontidão apareceu às
23h09min57s e o supervisor registrou `Entering` às 23h10min02,4534202s. O pedido direto ocorreu
0,4751 ms após esse aviso. O kernel registrou a saída do filho às 23h10min02,4567461s, e o
evento 566 marcou a entrada em `Sleep` às 23h10min02,4581938s. A saída ficou 3,3259 ms após o
aviso e 1,4477 ms antes de `Sleep`, pela correlação desses horários.
O SleepStudy confirmou 31,414909 s na fase `Sleep`, com alimentação em bateria.

As duas medições positivas de dezembro, com protocolos 6 e 7, tiveram margens de 7,6273 ms e
1,4477 ms antes de `Sleep`. A dispersão observada e as tentativas fora da janela permanecem
registradas. A margem para carga, a repetição na tomada e a qualificação térmica seguem
pendentes. A resposta terminal chegou ao controlador após a retomada.
Evidências da repetição em
`.artifacts/validation/windows-observation-ffce4ee405d04b81841b944ac1f5e81e/`.

## Supervisor na tomada, protocolo 7

A tentativa das 23h16 de 14 de dezembro de 2026 recebeu `Entering`, aceitou o pedido direto e
confirmou a saída do filho ocioso. O subcaso automatizado de notificação e encerramento passou.
A correlação temporal com a fase de baixo consumo ficou com **antecedência não demonstrada**.

| Marco | Horário local ou intervalo |
| --- | ---: |
| Aviso de suspensão recebido | 23h16min03,7660840s |
| Pedido direto de parada | 23h16min03,7666139s |
| Entrada em `Sleep` pelo evento 566 | 23h16min03,7711832s |
| Saída do filho registrada pelo kernel | 23h16min03,7729565s |
| Pedido após o aviso | 0,5299 ms |
| Saída após o aviso | 6,8725 ms |
| Saída depois da marca de entrada em `Sleep` | 1,7733 ms |
| Duração de `Sleep` no SleepStudy | 0,618109 s |

O SleepStudy confirmou alimentação pela tomada e motivo de saída `Input Mouse`. O cenário 15
entrou na fase `Sleep` 16. A prova mediu uma fase muito breve. O `Passed` do roteiro confirma
recebimento do aviso, pedido de parada e encerramento do filho. A aprovação integral também
depende da análise de antecedência, que falhou em demonstrar a saída anterior nesta tentativa.
A fase breve e a incerteza da correlação devem acompanhar essa conclusão. Repetir o ensaio
sem entrada de mouse após a solicitação de suspensão para observar uma fase sustentada e a
dispersão dos tempos. Os critérios de proteção do estresse continuam pendentes.

Resultado, TRX, eventos selecionados, cronologia e SleepStudy privado em
`.artifacts/validation/windows-observation-7ada843fc1cd441eb7984631e8173107/`.
