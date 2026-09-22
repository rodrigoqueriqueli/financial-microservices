param(
    [string]$BaseUrl = "http://localhost:8080",
    [int]$TransactionsPerSecond = 5,
    [int]$LoadDurationSeconds = 120,
    [int]$InjectAfterSeconds = 20,
    [int]$FaultDurationSeconds = 40,
    [string]$FaultScript = "",
    [string]$FaultArgs = "",
    [string]$ChaosService = "account-service",
    [string]$ChaosFault = "manual",
    [string]$LogFile = "scripts/experiments/experiment-log.csv"
)

$start = Get-Date
"timestamp,event" | Out-File -FilePath $LogFile -Encoding utf8
"$start,experiment-start" | Add-Content -Path $LogFile

$LoadGeneratorPath = Resolve-Path "$PSScriptRoot/../load/LoadGenerator.ps1"

$loadJob = Start-Job -ScriptBlock {
    param($baseUrl, $tps, $duration, $scriptPath)
    & $scriptPath -BaseUrl $baseUrl -TransactionsPerSecond $tps -DurationSeconds $duration
} -ArgumentList $BaseUrl, $TransactionsPerSecond, $LoadDurationSeconds, $LoadGeneratorPath

Start-Sleep -Seconds $InjectAfterSeconds

if ([string]::IsNullOrWhiteSpace($FaultScript) -eq $false) {
    $injectStart = Get-Date
    "$injectStart,fault-start" | Add-Content -Path $LogFile

    try {
        Invoke-RestMethod -Method Post -Uri "$BaseUrl/metrics/chaos/start" -ContentType "application/json" -Body (@{ service = $ChaosService; fault = $ChaosFault } | ConvertTo-Json)
    } catch {
        Write-Host "Failed to record chaos start marker."
    }

    $faultJob = Start-Job -ScriptBlock {
        param($faultScriptPath, $faultArguments)
        if ([string]::IsNullOrWhiteSpace($faultArguments)) {
            & $faultScriptPath
        } else {
            Invoke-Expression "& `"$faultScriptPath`" $faultArguments"
        }
    } -ArgumentList $FaultScript, $FaultArgs

    Wait-Job $faultJob | Out-Null
    $injectEnd = Get-Date
    "$injectEnd,fault-end" | Add-Content -Path $LogFile

    try {
        Invoke-RestMethod -Method Post -Uri "$BaseUrl/metrics/chaos/end" -ContentType "application/json" -Body (@{ service = $ChaosService; fault = $ChaosFault } | ConvertTo-Json)
    } catch {
        Write-Host "Failed to record chaos end marker."
    }
}

Wait-Job $loadJob | Out-Null

$end = Get-Date
"$end,experiment-end" | Add-Content -Path $LogFile

Receive-Job $loadJob | Out-Null
Get-Job | Remove-Job
