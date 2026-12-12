. "$PSScriptRoot\common.ps1"

Send-QueueMessage "collect-requests" '{"source":"manual"}'
Write-Host "Message sent to collect-requests. A new snapshot should appear in raw/snapshots/ within a minute."
