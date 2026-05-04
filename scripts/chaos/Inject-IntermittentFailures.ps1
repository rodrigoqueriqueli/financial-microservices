param(
    [Parameter(Mandatory = $true)]
    [string]$ContainerName,
    [int]$DurationSeconds = 60,
    [int]$IntervalSeconds = 5
)

$start = Get-Date
Write-Host "Intermittent failures started: $start"

$stopAt = (Get-Date).AddSeconds($DurationSeconds)
while ((Get-Date) -lt $stopAt) {
    docker pause $ContainerName | Out-Null
    Start-Sleep -Seconds 1
    docker unpause $ContainerName | Out-Null
    Start-Sleep -Seconds $IntervalSeconds
}

$end = Get-Date
Write-Host "Intermittent failures ended: $end"

docker inspect -f "{{.State.Status}}" $ContainerName
