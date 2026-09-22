<#
.SYNOPSIS
    Script mestre para execução automatizada de todos os cenários experimentais do TCC.
.DESCRIPTION
    Executa 12 cenários (6 tipos de falha × 2 configurações: com e sem resiliência),
    coletando métricas do Prometheus após cada execução e consolidando em CSV.

    Cenários:
      1. Baseline (sem falha)
      2. Consumer Outage (indisponibilidade do consumidor)
      3. Database Failure (falha no banco de dados)
      4. Intermittent Failures (falhas intermitentes)
      5. Network Latency (latência de rede / timeout)
      6. Message Loss (perda de mensagens)

    Para cada cenário, executa primeiro COM resiliência, depois SEM resiliência.
.PARAMETER TransactionsPerSecond
    Taxa de requisições por segundo durante carga (default: 5)
.PARAMETER LoadDurationSeconds
    Duração total da geração de carga por cenário (default: 120)
.PARAMETER FaultDurationSeconds
    Duração da injeção de falha (default: 40)
.PARAMETER InjectAfterSeconds
    Segundos de aquecimento antes de injetar falha (default: 20)
.PARAMETER CooldownSeconds
    Tempo de espera entre cenários para estabilização (default: 30)
.PARAMETER SkipTeardown
    Se definido, não derruba os containers entre trocas de compose
.PARAMETER StartFrom
    Número do cenário a partir do qual iniciar (1-12, útil para retomar)
#>
param(
    [int]$TransactionsPerSecond = 5,
    [int]$LoadDurationSeconds = 120,
    [int]$FaultDurationSeconds = 40,
    [int]$InjectAfterSeconds = 20,
    [int]$CooldownSeconds = 30,
    [switch]$SkipTeardown,
    [int]$StartFrom = 1
)

$ErrorActionPreference = "Continue"
$ScriptRoot = $PSScriptRoot
$ProjectRoot = Resolve-Path "$ScriptRoot/../.."
$ResultsDir = "$ScriptRoot/results"
$BaseUrl = "http://localhost:8080"
$PrometheusUrl = "http://localhost:9090"
$Timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$OutputCsv = "$ResultsDir/experiment-results_$Timestamp.csv"

# --- Criar diretório de resultados ---
if (-not (Test-Path $ResultsDir)) {
    New-Item -ItemType Directory -Path $ResultsDir -Force | Out-Null
}

# --- Log de execução ---
$MasterLog = "$ResultsDir/master-log_$Timestamp.txt"
function Write-Log {
    param([string]$Message, [string]$Color = "White")
    $ts = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $entry = "[$ts] $Message"
    Write-Host $entry -ForegroundColor $Color
    $entry | Add-Content -Path $MasterLog -Encoding utf8
}

# --- Funções auxiliares ---
function Start-Environment {
    param([string]$ComposeFile, [string]$Label)
    Write-Log "Subindo ambiente: $Label ($ComposeFile)" "Cyan"
    Push-Location $ProjectRoot
    docker compose -f $ComposeFile up --build -d 2>&1 | Out-Null
    Pop-Location
    Write-Log "Aguardando serviços ficarem healthy..." "Yellow"
    $maxWait = 240
    $elapsed = 0
    $restartAttempted = $false
    while ($elapsed -lt $maxWait) {
        Start-Sleep -Seconds 5
        $elapsed += 5

        # Verificar se algum container caiu e reiniciar
        $exited = docker ps -a --filter "status=exited" --format "{{.Names}}" 2>$null
        if ($exited -and -not $restartAttempted) {
            $exitedServices = ($exited | Where-Object { $_ -match "service" }) -join ", "
            if ($exitedServices) {
                Write-Log "Containers caidos detectados ($exitedServices). Reiniciando..." "Yellow"
                Push-Location $ProjectRoot
                docker compose -f $ComposeFile up -d 2>&1 | Out-Null
                Pop-Location
                $restartAttempted = $true
                Start-Sleep -Seconds 10
                $elapsed += 10
                continue
            }
        }

        $healthy = docker ps --filter "health=healthy" --format "{{.Names}}" 2>$null
        $accountReady = $healthy -match "account-service"
        $transactionReady = $healthy -match "transaction-service"
        $paymentReady = $healthy -match "payment-service"
        $prometheusReady = $healthy -match "prometheus"
        if ($accountReady -and $transactionReady -and $paymentReady -and $prometheusReady) {
            Write-Log "Todos os serviços estão healthy ($elapsed s)" "Green"
            return $true
        }
        Write-Host "  Aguardando... ($elapsed s)" -ForegroundColor DarkGray
    }
    Write-Log "TIMEOUT: Serviços não ficaram healthy em $maxWait s" "Red"
    return $false
}

function Stop-Environment {
    param([string]$ComposeFile)
    Write-Log "Derrubando ambiente..." "Yellow"
    Push-Location $ProjectRoot
    docker compose -f $ComposeFile down -v 2>&1 | Out-Null
    Pop-Location
    Start-Sleep -Seconds 10
    Write-Log "Ambiente derrubado." "Yellow"
}

function Wait-Cooldown {
    Write-Log "Cooldown de $CooldownSeconds segundos..." "DarkGray"
    Start-Sleep -Seconds $CooldownSeconds
}

function Reset-PrometheusMetrics {
    # Prometheus não tem reset nativo; resetamos via lifecycle API ou aguardamos
    # Como usamos counters absolutos, a coleta usa os valores atuais
    # O tear down + rebuild zera tudo naturalmente
    Write-Log "Métricas zeradas (rebuild do ambiente)" "DarkGray"
}

function Run-Scenario {
    param(
        [int]$Number,
        [string]$Name,
        [string]$ResilienceMode,
        [string]$ComposeFile,
        [string]$FaultScript,
        [string]$FaultArgs,
        [string]$ChaosService,
        [string]$ChaosFault
    )

    Write-Log "" 
    Write-Log "============================================================" "Magenta"
    Write-Log "  CENARIO $Number/12: $Name [$ResilienceMode]" "Magenta"
    Write-Log "============================================================" "Magenta"

    # Subir ambiente
    $envReady = Start-Environment -ComposeFile $ComposeFile -Label "$Name ($ResilienceMode)"
    if (-not $envReady) {
        Write-Log "ERRO: Ambiente não ficou pronto. Pulando cenário $Number." "Red"
        Stop-Environment -ComposeFile $ComposeFile
        return
    }

    # Aguardar estabilização pós-startup
    Write-Log "Aquecimento de 10s pos-startup..." "DarkGray"
    Start-Sleep -Seconds 10

    # Executar o experimento
    Write-Log "Iniciando carga: $TransactionsPerSecond TPS por $LoadDurationSeconds s" "White"
    
    $experimentLog = "$ResultsDir/log_${Timestamp}_${Number}_${Name}_${ResilienceMode}.csv"
    
    $experimentParams = @{
        BaseUrl              = $BaseUrl
        TransactionsPerSecond = $TransactionsPerSecond
        LoadDurationSeconds  = $LoadDurationSeconds
        InjectAfterSeconds   = $InjectAfterSeconds
        FaultScript          = $FaultScript
        FaultArgs            = $FaultArgs
        ChaosService         = $ChaosService
        ChaosFault           = $ChaosFault
        LogFile              = $experimentLog
    }

    & "$ScriptRoot/Run-Experiment.ps1" @experimentParams

    # Aguardar processamento final das mensagens em trânsito
    Write-Log "Aguardando 15s para mensagens em transito serem processadas..." "DarkGray"
    Start-Sleep -Seconds 15

    # Coletar métricas
    Write-Log "Coletando métricas do Prometheus..." "Cyan"
    & "$ScriptRoot/Collect-Metrics.ps1" `
        -PrometheusUrl $PrometheusUrl `
        -OutputFile $OutputCsv `
        -ExperimentName $Name `
        -ResilienceMode $ResilienceMode `
        -DurationSeconds $LoadDurationSeconds

    # Capturar logs dos containers como evidência
    $logsDir = "$ResultsDir/logs"
    if (-not (Test-Path $logsDir)) {
        New-Item -ItemType Directory -Path $logsDir -Force | Out-Null
    }
    Write-Log "Salvando logs dos containers..." "DarkGray"
    $logPrefix = "${Timestamp}_${Number}_${Name}_${ResilienceMode}"
    docker logs account-service     2>&1 | Out-File -FilePath "$logsDir/${logPrefix}_account-service.log" -Encoding utf8
    docker logs transaction-service 2>&1 | Out-File -FilePath "$logsDir/${logPrefix}_transaction-service.log" -Encoding utf8
    docker logs payment-service     2>&1 | Out-File -FilePath "$logsDir/${logPrefix}_payment-service.log" -Encoding utf8
    docker logs rabbitmq            2>&1 | Out-File -FilePath "$logsDir/${logPrefix}_rabbitmq.log" -Encoding utf8
    Write-Log "Logs salvos em: $logsDir" "DarkGray"

    # Derrubar ambiente
    if (-not $SkipTeardown) {
        Stop-Environment -ComposeFile $ComposeFile
        Wait-Cooldown
    }
}

# ============================================================
# DEFINIÇÃO DOS 12 CENÁRIOS
# ============================================================

$scenarios = @(
    # --- COM RESILIÊNCIA ---
    @{
        Number          = 1
        Name            = "baseline"
        ResilienceMode  = "com-resiliencia"
        ComposeFile     = "docker-compose.yml"
        FaultScript     = ""
        FaultArgs       = ""
        ChaosService    = ""
        ChaosFault      = ""
    },
    @{
        Number          = 2
        Name            = "consumer-outage"
        ResilienceMode  = "com-resiliencia"
        ComposeFile     = "docker-compose.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-ConsumerOutage.ps1"
        FaultArgs       = "-ContainerName transaction-service -DurationSeconds $FaultDurationSeconds -Mode pause"
        ChaosService    = "transaction-service"
        ChaosFault      = "consumer-outage"
    },
    @{
        Number          = 3
        Name            = "database-failure"
        ResilienceMode  = "com-resiliencia"
        ComposeFile     = "docker-compose.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-DatabaseFailure.ps1"
        FaultArgs       = "-ContainerName postgres-transaction -DurationSeconds $FaultDurationSeconds -Mode pause"
        ChaosService    = "transaction-service"
        ChaosFault      = "database-failure"
    },
    @{
        Number          = 4
        Name            = "intermittent-failures"
        ResilienceMode  = "com-resiliencia"
        ComposeFile     = "docker-compose.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-IntermittentFailures.ps1"
        FaultArgs       = "-ContainerName transaction-service -DurationSeconds $FaultDurationSeconds -IntervalSeconds 5"
        ChaosService    = "transaction-service"
        ChaosFault      = "intermittent"
    },
    @{
        Number          = 5
        Name            = "network-latency"
        ResilienceMode  = "com-resiliencia"
        ComposeFile     = "docker-compose.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-Latency.ps1"
        FaultArgs       = "-ContainerName rabbitmq -DelayMs 2000 -DurationSeconds $FaultDurationSeconds"
        ChaosService    = "rabbitmq"
        ChaosFault      = "latency"
    },
    @{
        Number          = 6
        Name            = "message-loss"
        ResilienceMode  = "com-resiliencia"
        ComposeFile     = "docker-compose.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-MessageLoss.ps1"
        FaultArgs       = "-ContainerName rabbitmq -LossPercent 30 -DurationSeconds $FaultDurationSeconds"
        ChaosService    = "rabbitmq"
        ChaosFault      = "message-loss"
    },
    # --- SEM RESILIÊNCIA ---
    @{
        Number          = 7
        Name            = "baseline"
        ResilienceMode  = "sem-resiliencia"
        ComposeFile     = "docker-compose.no-resilience.yml"
        FaultScript     = ""
        FaultArgs       = ""
        ChaosService    = ""
        ChaosFault      = ""
    },
    @{
        Number          = 8
        Name            = "consumer-outage"
        ResilienceMode  = "sem-resiliencia"
        ComposeFile     = "docker-compose.no-resilience.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-ConsumerOutage.ps1"
        FaultArgs       = "-ContainerName transaction-service -DurationSeconds $FaultDurationSeconds -Mode pause"
        ChaosService    = "transaction-service"
        ChaosFault      = "consumer-outage"
    },
    @{
        Number          = 9
        Name            = "database-failure"
        ResilienceMode  = "sem-resiliencia"
        ComposeFile     = "docker-compose.no-resilience.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-DatabaseFailure.ps1"
        FaultArgs       = "-ContainerName postgres-transaction -DurationSeconds $FaultDurationSeconds -Mode pause"
        ChaosService    = "transaction-service"
        ChaosFault      = "database-failure"
    },
    @{
        Number          = 10
        Name            = "intermittent-failures"
        ResilienceMode  = "sem-resiliencia"
        ComposeFile     = "docker-compose.no-resilience.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-IntermittentFailures.ps1"
        FaultArgs       = "-ContainerName transaction-service -DurationSeconds $FaultDurationSeconds -IntervalSeconds 5"
        ChaosService    = "transaction-service"
        ChaosFault      = "intermittent"
    },
    @{
        Number          = 11
        Name            = "network-latency"
        ResilienceMode  = "sem-resiliencia"
        ComposeFile     = "docker-compose.no-resilience.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-Latency.ps1"
        FaultArgs       = "-ContainerName rabbitmq -DelayMs 2000 -DurationSeconds $FaultDurationSeconds"
        ChaosService    = "rabbitmq"
        ChaosFault      = "latency"
    },
    @{
        Number          = 12
        Name            = "message-loss"
        ResilienceMode  = "sem-resiliencia"
        ComposeFile     = "docker-compose.no-resilience.yml"
        FaultScript     = "$ScriptRoot/../chaos/Inject-MessageLoss.ps1"
        FaultArgs       = "-ContainerName rabbitmq -LossPercent 30 -DurationSeconds $FaultDurationSeconds"
        ChaosService    = "rabbitmq"
        ChaosFault      = "message-loss"
    }
)

# ============================================================
# EXECUÇÃO
# ============================================================

$totalStart = Get-Date
Write-Log "================================================================"
Write-Log "  INICIO DA BATERIA EXPERIMENTAL - TCC" "Green"
Write-Log "  Configuracao: $TransactionsPerSecond TPS, ${LoadDurationSeconds}s carga, ${FaultDurationSeconds}s falha"
Write-Log "  Resultados: $OutputCsv"
Write-Log "  Inicio: $totalStart"
Write-Log "================================================================"
Write-Log ""

$scenariosToRun = $scenarios | Where-Object { $_.Number -ge $StartFrom }

foreach ($scenario in $scenariosToRun) {
    Run-Scenario @scenario
}

$totalEnd = Get-Date
$totalDuration = $totalEnd - $totalStart

Write-Log ""
Write-Log "================================================================" "Green"
Write-Log "  BATERIA EXPERIMENTAL CONCLUIDA" "Green"
Write-Log "  Duracao total: $($totalDuration.ToString('hh\:mm\:ss'))"
Write-Log "  Resultados em: $OutputCsv"
Write-Log "  Log em: $MasterLog"
Write-Log "================================================================" "Green"
Write-Log ""
Write-Log "Proximo passo: Execute Generate-Report.ps1 para gerar a tabela comparativa."
