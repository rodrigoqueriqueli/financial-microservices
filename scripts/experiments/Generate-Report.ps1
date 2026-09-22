<#
.SYNOPSIS
    Gera relatório consolidado com tabela comparativa dos resultados experimentais.
.DESCRIPTION
    Lê o CSV gerado pelo Run-AllExperiments.ps1 e produz:
    1. Tabela comparativa lado-a-lado (com vs sem resiliência)
    2. Cálculo do delta/ganho percentual por cenário
    3. Resumo executivo com destaques dos resultados
    4. Exportação em formato Markdown (para inclusão direta no TCC)
.PARAMETER InputCsv
    Caminho do CSV de entrada (gerado por Collect-Metrics.ps1)
.PARAMETER OutputDir
    Diretório onde os relatórios serão salvos
#>
param(
    [string]$InputCsv = "",
    [string]$OutputDir = ""
)

$ScriptRoot = $PSScriptRoot
$ResultsDir = "$ScriptRoot/results"

# Auto-detectar o CSV mais recente se não informado
if ([string]::IsNullOrWhiteSpace($InputCsv)) {
    $csvFiles = Get-ChildItem -Path $ResultsDir -Filter "experiment-results_*.csv" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending
    if ($csvFiles.Count -eq 0) {
        Write-Host "ERRO: Nenhum arquivo CSV de resultados encontrado em $ResultsDir" -ForegroundColor Red
        Write-Host "Execute Run-AllExperiments.ps1 primeiro." -ForegroundColor Yellow
        exit 1
    }
    $InputCsv = $csvFiles[0].FullName
    Write-Host "Usando CSV mais recente: $InputCsv" -ForegroundColor Cyan
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = $ResultsDir
}

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
}

# --- Importar dados ---
$data = Import-Csv -Path $InputCsv -Encoding utf8

if ($data.Count -eq 0) {
    Write-Host "ERRO: CSV vazio ou sem dados." -ForegroundColor Red
    exit 1
}

Write-Host "`n========================================" -ForegroundColor Green
Write-Host "  GERACAO DE RELATORIO CONSOLIDADO" -ForegroundColor Green
Write-Host "========================================`n" -ForegroundColor Green

# --- Agrupar por cenário ---
$cenarios = $data | Group-Object -Property experimento

# --- Gerar tabela comparativa ---
$Timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$mdFile = "$OutputDir/relatorio-comparativo_$Timestamp.md"
$csvComparativo = "$OutputDir/tabela-comparativa_$Timestamp.csv"

# Cabeçalho Markdown
$md = @"
# Resultados Experimentais - Análise Comparativa

**Data de execução:** $(Get-Date -Format "dd/MM/yyyy HH:mm")  
**Arquivo de dados:** $(Split-Path -Leaf $InputCsv)

---

## 1. Tabela Comparativa: Taxa de Sucesso do Processamento (TSP)

| Cenário | TSP COM Resiliência (%) | TSP SEM Resiliência (%) | Delta (p.p.) | Ganho Relativo (%) |
|---------|:-----------------------:|:-----------------------:|:------------:|:------------------:|
"@

# CSV comparativo
$csvHeader = "cenario,tsp_com,tsp_sem,delta_pp,ganho_relativo_pct,retries_com,dlq_com,retries_sem,dlq_sem,latencia_p99_com_ms,latencia_p99_sem_ms"
$csvRows = @()

foreach ($cenario in $cenarios) {
    $nome = $cenario.Name
    $comRes = $cenario.Group | Where-Object { $_.resiliencia -eq "com-resiliencia" }
    $semRes = $cenario.Group | Where-Object { $_.resiliencia -eq "sem-resiliencia" }

    $tspCom = if ($comRes) { [double]$comRes.tsp_global } else { "N/A" }
    $tspSem = if ($semRes) { [double]$semRes.tsp_global } else { "N/A" }

    if ($tspCom -ne "N/A" -and $tspSem -ne "N/A") {
        $delta = [Math]::Round($tspCom - $tspSem, 2)
        $ganho = if ($tspSem -gt 0) { [Math]::Round((($tspCom - $tspSem) / $tspSem) * 100, 2) } else { "N/A" }
    } else {
        $delta = "N/A"
        $ganho = "N/A"
    }

    $retriesCom = if ($comRes) { $comRes.retries_total } else { "0" }
    $dlqCom = if ($comRes) { $comRes.dlq_total } else { "0" }
    $retriesSem = if ($semRes) { $semRes.retries_total } else { "0" }
    $dlqSem = if ($semRes) { $semRes.dlq_total } else { "0" }
    $latP99Com = if ($comRes) { $comRes.latencia_p99_transaction_ms } else { "0" }
    $latP99Sem = if ($semRes) { $semRes.latencia_p99_transaction_ms } else { "0" }

    $deltaStr = if ($delta -ne "N/A") { if ($delta -ge 0) { "+$delta" } else { "$delta" } } else { "N/A" }
    $ganhoStr = if ($ganho -ne "N/A") { if ([double]$ganho -ge 0) { "+$ganho%" } else { "$ganho%" } } else { "N/A" }

    $md += "| $nome | $tspCom | $tspSem | $deltaStr | $ganhoStr |`n"
    $csvRows += "$nome,$tspCom,$tspSem,$delta,$ganho,$retriesCom,$dlqCom,$retriesSem,$dlqSem,$latP99Com,$latP99Sem"
}

# --- Tabela de Retries e DLQ ---
$md += @"

---

## 2. Mecanismos de Recuperação: Retries e DLQ

| Cenário | Retries (COM) | DLQ (COM) | Retries (SEM) | DLQ (SEM) |
|---------|:-------------:|:---------:|:-------------:|:---------:|
"@

foreach ($cenario in $cenarios) {
    $nome = $cenario.Name
    $comRes = $cenario.Group | Where-Object { $_.resiliencia -eq "com-resiliencia" }
    $semRes = $cenario.Group | Where-Object { $_.resiliencia -eq "sem-resiliencia" }

    $retriesCom = if ($comRes) { $comRes.retries_total } else { "0" }
    $dlqCom = if ($comRes) { $comRes.dlq_total } else { "0" }
    $retriesSem = if ($semRes) { $semRes.retries_total } else { "0" }
    $dlqSem = if ($semRes) { $semRes.dlq_total } else { "0" }

    $md += "| $nome | $retriesCom | $dlqCom | $retriesSem | $dlqSem |`n"
}

# --- Tabela de Latência ---
$md += @"

---

## 3. Latência de Processamento (p99) - Transaction Service

| Cenário | p99 COM Resiliência (ms) | p99 SEM Resiliência (ms) | Diferença (ms) |
|---------|:------------------------:|:------------------------:|:--------------:|
"@

foreach ($cenario in $cenarios) {
    $nome = $cenario.Name
    $comRes = $cenario.Group | Where-Object { $_.resiliencia -eq "com-resiliencia" }
    $semRes = $cenario.Group | Where-Object { $_.resiliencia -eq "sem-resiliencia" }

    $latCom = if ($comRes) { [double]$comRes.latencia_p99_transaction_ms } else { 0 }
    $latSem = if ($semRes) { [double]$semRes.latencia_p99_transaction_ms } else { 0 }
    $diff = [Math]::Round($latCom - $latSem, 1)

    $md += "| $nome | $latCom | $latSem | $diff |`n"
}

# --- Tabela de Throughput ---
$md += @"

---

## 4. Throughput (mensagens/segundo)

| Cenário | Throughput COM (msg/s) | Throughput SEM (msg/s) |
|---------|:---------------------:|:---------------------:|
"@

foreach ($cenario in $cenarios) {
    $nome = $cenario.Name
    $comRes = $cenario.Group | Where-Object { $_.resiliencia -eq "com-resiliencia" }
    $semRes = $cenario.Group | Where-Object { $_.resiliencia -eq "sem-resiliencia" }

    $tpCom = if ($comRes) { $comRes.throughput_transaction_msg_s } else { "0" }
    $tpSem = if ($semRes) { $semRes.throughput_transaction_msg_s } else { "0" }

    $md += "| $nome | $tpCom | $tpSem |`n"
}

# --- Resumo Executivo ---
$md += @"

---

## 5. Resumo Executivo

### Observações Gerais

"@

# Calcular médias globais
$comData = $data | Where-Object { $_.resiliencia -eq "com-resiliencia" }
$semData = $data | Where-Object { $_.resiliencia -eq "sem-resiliencia" }

if ($comData.Count -gt 0 -and $semData.Count -gt 0) {
    $avgTspCom = [Math]::Round(($comData | ForEach-Object { [double]$_.tsp_global } | Measure-Object -Average).Average, 2)
    $avgTspSem = [Math]::Round(($semData | ForEach-Object { [double]$_.tsp_global } | Measure-Object -Average).Average, 2)
    $totalRetriesCom = ($comData | ForEach-Object { [double]$_.retries_total } | Measure-Object -Sum).Sum
    $totalDlqCom = ($comData | ForEach-Object { [double]$_.dlq_total } | Measure-Object -Sum).Sum
    $totalDlqSem = ($semData | ForEach-Object { [double]$_.dlq_total } | Measure-Object -Sum).Sum

    $md += @"
- **TSP médio COM resiliência:** $avgTspCom%
- **TSP médio SEM resiliência:** $avgTspSem%
- **Ganho médio:** $([Math]::Round($avgTspCom - $avgTspSem, 2)) pontos percentuais
- **Total de retries executados (com resiliência):** $totalRetriesCom
- **Total de mensagens em DLQ (com resiliência):** $totalDlqCom
- **Total de mensagens perdidas (sem resiliência):** $totalDlqSem (mensagens com erro sem recuperação)

### Conclusões Preliminares

1. Os mecanismos de retry com backoff exponencial demonstraram [PREENCHER com análise dos dados]
2. A DLQ atuou como rede de segurança, retendo [PREENCHER] mensagens que falharam após todas as tentativas
3. O cenário de [PREENCHER - identificar o mais impactante] apresentou a maior diferença entre as configurações
4. A latência adicional introduzida pelo mecanismo de retry foi de [PREENCHER] ms em média

---

*Relatório gerado automaticamente por Generate-Report.ps1*  
*Dados coletados via Prometheus API durante execução dos experimentos*
"@
} else {
    $md += "Dados insuficientes para gerar resumo. Verifique se ambas as configurações foram executadas.`n"
}

# --- Salvar arquivos ---
$md | Out-File -FilePath $mdFile -Encoding utf8
Write-Host "Relatorio Markdown gerado: $mdFile" -ForegroundColor Green

# Salvar CSV comparativo
$csvHeader | Out-File -FilePath $csvComparativo -Encoding utf8
$csvRows | ForEach-Object { $_ | Add-Content -Path $csvComparativo -Encoding utf8 }
Write-Host "Tabela comparativa CSV: $csvComparativo" -ForegroundColor Green

# --- Exibir resumo no console ---
Write-Host "`n--- RESUMO RAPIDO ---" -ForegroundColor Cyan
Write-Host "Cenarios analisados: $($cenarios.Count)"
if ($comData.Count -gt 0 -and $semData.Count -gt 0) {
    Write-Host "TSP medio COM resiliencia: $avgTspCom%" -ForegroundColor Green
    Write-Host "TSP medio SEM resiliencia: $avgTspSem%" -ForegroundColor $(if ($avgTspSem -lt 80) { "Red" } else { "Yellow" })
    Write-Host "Ganho medio: $([Math]::Round($avgTspCom - $avgTspSem, 2)) p.p." -ForegroundColor Green
}
Write-Host ""
