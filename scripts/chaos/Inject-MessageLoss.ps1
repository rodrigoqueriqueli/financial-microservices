param(
    [Parameter(Mandatory = $true)]
    [string]$ContainerName,
    [int]$LossPercent = 30,
    [int]$DurationSeconds = 60
)

$start = Get-Date
Write-Host "Message loss injection started: $start"

docker exec $ContainerName sh -c "tc qdisc add dev eth0 root netem loss ${LossPercent}%" | Out-Null

Start-Sleep -Seconds $DurationSeconds

docker exec $ContainerName sh -c "tc qdisc del dev eth0 root netem" | Out-Null

$end = Get-Date
Write-Host "Message loss injection ended: $end"

docker exec $ContainerName sh -c "tc qdisc show dev eth0"
