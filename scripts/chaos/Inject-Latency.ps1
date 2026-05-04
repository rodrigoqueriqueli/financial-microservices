param(
    [Parameter(Mandatory = $true)]
    [string]$ContainerName,
    [int]$DelayMs = 2000,
    [int]$DurationSeconds = 60
)

$start = Get-Date
Write-Host "Latency injection started: $start"

docker exec $ContainerName sh -c "tc qdisc add dev eth0 root netem delay ${DelayMs}ms" | Out-Null

Start-Sleep -Seconds $DurationSeconds

docker exec $ContainerName sh -c "tc qdisc del dev eth0 root netem" | Out-Null

$end = Get-Date
Write-Host "Latency injection ended: $end"

docker exec $ContainerName sh -c "tc qdisc show dev eth0"
