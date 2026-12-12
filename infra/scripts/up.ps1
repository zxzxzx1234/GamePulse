param([switch]$Force)

. "$PSScriptRoot\common.ps1"
Assert-MainBranch -Force:$Force

Write-Host "Registering Microsoft.App (needed for the processor VNet integration)"
az provider register -n Microsoft.App --wait -o none
Assert-Ok "Register Microsoft.App"

Set-AppTfVars

Push-Location "$Root\infra\app"
try {
    terraform init -input=false -reconfigure -backend-config="storage_account_name=$StorageName"
    Assert-Ok "terraform init"
    terraform apply -input=false
    Assert-Ok "terraform apply"
    $url = terraform output -raw web_url
}
finally {
    Pop-Location
}

Remove-KeyStorageSetting $AppRg $ProcessorName

& "$PSScriptRoot\db-init.ps1"
& "$PSScriptRoot\deploy-code.ps1" -Apps processor, web -Force:$Force

Write-Host "Asking the processor to backfill the history from Blob"
Send-QueueMessage "snapshots" '{"blobName":"backfill"}'

Write-Host ""
Write-Host "GamePulse is up: $url"
Write-Host "History backfill runs now, prices show up within a few minutes."
Write-Host "Stop the local processor while the app stack is up, both read the same queues."
Write-Host "When you are done for the day run: .\infra\scripts\down.ps1"
