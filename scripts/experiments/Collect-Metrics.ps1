<#
.SYNOPSIS
    Coleta métricas do Prometheus via HTTP API e exporta para CSV.
.DESCRIPTION
    Consulta as métricas-chave do experimento (TSP, latência, retries, DLQ, throughput, erros)
    diretamente da API do Prometheus e grava os resultados em um arquivo CSV.
.PARAMETER PrometheusUrl
    URL base do Prometheus (default: http://localhost:9090)
.PARAMETER OutputFile
    Caminho do arquivo CSV de saída
.PARAMETER ExperimentName
    Nome do cenário para identificação na tabela
.PARAMETER ResilienceMode
    "com-resiliencia" ou "sem-resiliencia"
.PARAMETER DurationSeconds
    Duração do experimento em segundos (para calcular throughput médio)
#>
param(
    [string]$PrometheusUrl = "http://localhost:9090",
    [string]$OutputFile = "scripts/experiments/results/metrics.csv",
    [string]$ExperimentName = "baseline",
    [string]$ResilienceMode = "com-resiliencia",
    [int]$DurationSeconds = 120
)

function Invoke-PromQuery {
    param([string]$Query)
    $encoded = [System.Uri]::EscapeDataString($Query)
    $uri = "$PrometheusUrl/api/v1/query?query=$encoded"
    try {
        $response = Invoke-RestMethod -Uri $uri -Method Get -TimeoutSec 10
        if ($response.status -eq "success" -and $response.data.result.Count -gt 0) {
            return $response.data.result
        }
        return @()
    }
    catch {
        Write-Warning "Prometheus query failed: $Query - $_"
        return @()
    }
}

function Get-ScalarValue {
    param([string]$Query)
    $result = Invoke-PromQuery -Query $Query
    if ($result.Count -gt 0) {
        return [double]$result[0].value[1]
    }
    return 0.0
}

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "  COLETA DE METRICAS - $ExperimentName ($ResilienceMode)" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

# --- Métricas de Sucesso (por serviço) ---
$successTransaction = Get-ScalarValue -Query 'message_processing_total{service="transaction-service",outcome="success"}'
$successPayment = Get-ScalarValue -Query 'message_processing_total{service="payment-service",outcome="success"}'

# --- Métricas de Erro (por serviço) ---
$errorTransaction = Get-ScalarValue -Query 'message_processing_total{service="transaction-service",outcome="error"}'
$errorPayment = Get-ScalarValue -Query 'message_processing_total{service="payment-service",outcome="error"}'

# --- Total de mensagens processadas (sucesso + erro) ---
$totalTransaction = $successTransaction + $errorTransaction
$totalPayment = $successPayment + $errorPayment

# --- Taxa de Sucesso do Processamento (TSP) ---
$tspTransaction = if ($totalTransaction -gt 0) { [Math]::Round(($successTransaction / $totalTransaction) * 100, 2) } else { 0 }
$tspPayment = if ($totalPayment -gt 0) { [Math]::Round(($successPayment / $totalPayment) * 100, 2) } else { 0 }
$tspGlobal = if (($totalTransaction + $totalPayment) -gt 0) { [Math]::Round((($successTransaction + $successPayment) / ($totalTransaction + $totalPayment)) * 100, 2) } else { 0 }

# --- Retries ---
$retriesTransaction = Get-ScalarValue -Query 'message_retry_total{service="transaction-service"}'
$retriesPayment = Get-ScalarValue -Query 'message_retry_total{service="payment-service"}'
$retriesTotal = $retriesTransaction + $retriesPayment

# --- DLQ ---
$dlqTransaction = Get-ScalarValue -Query 'message_dlq_total{service="transaction-service"}'
$dlqPayment = Get-ScalarValue -Query 'message_dlq_total{service="payment-service"}'
$dlqTotal = $dlqTransaction + $dlqPayment

# --- Latência (percentis) via histograma ---
$latP50Transaction = Get-ScalarValue -Query 'histogram_quantile(0.50, rate(message_processing_duration_seconds_bucket{service="transaction-service"}[2m]))'
$latP90Transaction = Get-ScalarValue -Query 'histogram_quantile(0.90, rate(message_processing_duration_seconds_bucket{service="transaction-service"}[2m]))'
$latP99Transaction = Get-ScalarValue -Query 'histogram_quantile(0.99, rate(message_processing_duration_seconds_bucket{service="transaction-service"}[2m]))'

$latP50Payment = Get-ScalarValue -Query 'histogram_quantile(0.50, rate(message_processing_duration_seconds_bucket{service="payment-service"}[2m]))'
$latP90Payment = Get-ScalarValue -Query 'histogram_quantile(0.90, rate(message_processing_duration_seconds_bucket{service="payment-service"}[2m]))'
$latP99Payment = Get-ScalarValue -Query 'histogram_quantile(0.99, rate(message_processing_duration_seconds_bucket{service="payment-service"}[2m]))'

# --- Throughput (mensagens por segundo) ---
$throughputTransaction = if ($DurationSeconds -gt 0) { [Math]::Round($totalTransaction / $DurationSeconds, 2) } else { 0 }
$throughputPayment = if ($DurationSeconds -gt 0) { [Math]::Round($totalPayment / $DurationSeconds, 2) } else { 0 }

# --- Exibir resumo no console ---
Write-Host "  TSP Global: $tspGlobal%" -ForegroundColor $(if ($tspGlobal -ge 95) { "Green" } elseif ($tspGlobal -ge 80) { "Yellow" } else { "Red" })
Write-Host "  TSP Transaction Service: $tspTransaction%"
Write-Host "  TSP Payment Service: $tspPayment%"
Write-Host "  Retries Total: $retriesTotal (Transaction: $retriesTransaction, Payment: $retriesPayment)"
Write-Host "  DLQ Total: $dlqTotal (Transaction: $dlqTransaction, Payment: $dlqPayment)"
Write-Host "  Latencia p50/p90/p99 (Transaction): $([Math]::Round($latP50Transaction * 1000, 1))ms / $([Math]::Round($latP90Transaction * 1000, 1))ms / $([Math]::Round($latP99Transaction * 1000, 1))ms"
Write-Host "  Latencia p50/p90/p99 (Payment): $([Math]::Round($latP50Payment * 1000, 1))ms / $([Math]::Round($latP90Payment * 1000, 1))ms / $([Math]::Round($latP99Payment * 1000, 1))ms"
Write-Host "  Throughput (Transaction): $throughputTransaction msg/s"
Write-Host "  Throughput (Payment): $throughputPayment msg/s"
Write-Host "  Mensagens Processadas: Transaction=$totalTransaction, Payment=$totalPayment"
Write-Host ""

# --- Gravar no CSV ---
$outputDir = Split-Path -Parent $OutputFile
if (-not (Test-Path $outputDir)) {
    New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
}

$headerNeeded = -not (Test-Path $OutputFile)
if ($headerNeeded) {
    "experimento,resiliencia,tsp_global,tsp_transaction,tsp_payment,sucesso_transaction,sucesso_payment,erro_transaction,erro_payment,retries_total,retries_transaction,retries_payment,dlq_total,dlq_transaction,dlq_payment,latencia_p50_transaction_ms,latencia_p90_transaction_ms,latencia_p99_transaction_ms,latencia_p50_payment_ms,latencia_p90_payment_ms,latencia_p99_payment_ms,throughput_transaction_msg_s,throughput_payment_msg_s,total_mensagens_transaction,total_mensagens_payment" | Out-File -FilePath $OutputFile -Encoding utf8
}

$row = "$ExperimentName,$ResilienceMode,$tspGlobal,$tspTransaction,$tspPayment,$successTransaction,$successPayment,$errorTransaction,$errorPayment,$retriesTotal,$retriesTransaction,$retriesPayment,$dlqTotal,$dlqTransaction,$dlqPayment,$([Math]::Round($latP50Transaction * 1000, 1)),$([Math]::Round($latP90Transaction * 1000, 1)),$([Math]::Round($latP99Transaction * 1000, 1)),$([Math]::Round($latP50Payment * 1000, 1)),$([Math]::Round($latP90Payment * 1000, 1)),$([Math]::Round($latP99Payment * 1000, 1)),$throughputTransaction,$throughputPayment,$totalTransaction,$totalPayment"

$row | Add-Content -Path $OutputFile -Encoding utf8

Write-Host "  Metricas gravadas em: $OutputFile" -ForegroundColor Green
Write-Host ""
