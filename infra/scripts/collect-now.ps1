. "$PSScriptRoot\common.ps1"

$token = az account get-access-token --resource https://servicebus.azure.net --query accessToken -o tsv
Assert-Ok "Service Bus token"

Invoke-RestMethod -Method Post -Uri "https://$SbNamespace.servicebus.windows.net/collect-requests/messages" `
    -Headers @{ Authorization = "Bearer $token" } -ContentType "application/json" -Body '{"source":"manual"}'
Write-Host "Message sent to collect-requests. A new snapshot should appear in raw/snapshots/ within a minute."
