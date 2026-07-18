param(
  [Parameter(Mandatory=$true)][string]$Text,
  [string]$BaseUrl = "http://localhost:5000",
  [int]$TimeoutSeconds = 60
)
$payload = @{ text = $Text } | ConvertTo-Json
$created = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/v1/tasks" -ContentType "application/json" -Body $payload
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
do {
  Start-Sleep -Milliseconds 500
  $result = Invoke-RestMethod -Uri "$BaseUrl/api/v1/tasks/$($created.id)"
  Write-Host "[$($result.state)] $($created.id)"
  if ($result.state -in @('passed','blocked')) { $result | ConvertTo-Json; exit 0 }
} while ((Get-Date) -lt $deadline)
throw "Timed out waiting for task $($created.id)"
