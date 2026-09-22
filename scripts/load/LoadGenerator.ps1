param(
    [string]$BaseUrl = "http://localhost:8080",
    [int]$TransactionsPerSecond = 5,
    [int]$DurationSeconds = 60,
    [decimal]$Amount = 10,
    [Guid]$AccountId = [Guid]::Empty
)

$start = Get-Date
Write-Host "Load generation started: $start"

$client = New-Object System.Net.Http.HttpClient
$stopAt = (Get-Date).AddSeconds($DurationSeconds)
$intervalMs = [Math]::Max([int](1000 / [Math]::Max($TransactionsPerSecond, 1)), 1)

function Send-Request {
    param([Guid]$AccountIdParam)

    $payload = @{ amount = $Amount } | ConvertTo-Json
    $content = New-Object System.Net.Http.StringContent($payload, [System.Text.Encoding]::UTF8, "application/json")
    $uri = "$BaseUrl/accounts/$AccountIdParam/debit"
    $task = $client.PostAsync($uri, $content)
    $task.Wait()
}

if ($AccountId -eq [Guid]::Empty) {
    $payload = @{ ownerId = [Guid]::NewGuid(); initialBalance = 100000 } | ConvertTo-Json
    $content = New-Object System.Net.Http.StringContent($payload, [System.Text.Encoding]::UTF8, "application/json")
    $createTask = $client.PostAsync("$BaseUrl/accounts", $content)
    $createTask.Wait()
    $response = $createTask.Result
    $body = $response.Content.ReadAsStringAsync().Result
    $account = $body | ConvertFrom-Json
    $AccountId = [Guid]$account.id
    Write-Host "Created account: $AccountId"
}

while ((Get-Date) -lt $stopAt) {
    Send-Request -AccountIdParam $AccountId
    Start-Sleep -Milliseconds $intervalMs
}

$end = Get-Date
Write-Host "Load generation ended: $end"
