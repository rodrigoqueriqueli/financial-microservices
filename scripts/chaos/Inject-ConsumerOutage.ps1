param(
    [Parameter(Mandatory = $true)]
    [string]$ContainerName,
    [int]$DurationSeconds = 60,
    [ValidateSet("stop", "pause")]
    [string]$Mode = "stop"
)

$start = Get-Date
Write-Host "Consumer outage started: $start"

if ($Mode -eq "pause") {
    docker pause $ContainerName | Out-Null
} else {
    docker stop $ContainerName | Out-Null
}

docker inspect -f "{{.State.Status}}" $ContainerName

Start-Sleep -Seconds $DurationSeconds

if ($Mode -eq "pause") {
    docker unpause $ContainerName | Out-Null
} else {
    docker start $ContainerName | Out-Null
}

$end = Get-Date
Write-Host "Consumer outage ended: $end"

docker inspect -f "{{.State.Status}}" $ContainerName
