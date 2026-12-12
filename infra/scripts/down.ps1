. "$PSScriptRoot\common.ps1"

if ((az group exists -n $AppRg) -ne "true") {
    Write-Host "$AppRg does not exist, nothing to destroy"
    exit 0
}

Write-Host "This destroys ${AppRg}: web app, processor, SQL database (wishlists, alerts, notifications), Key Vault, network."
Write-Host "The core stack keeps collecting, price history in Blob is kept."
$answer = Read-Host "Type 'destroy' to continue"
if ($answer -ne "destroy") {
    Write-Host "Cancelled"
    exit 0
}

Set-AppTfVars

Push-Location "$Root\infra\app"
try {
    terraform init -input=false -reconfigure -backend-config="storage_account_name=$StorageName"
    Assert-Ok "terraform init"
    terraform destroy -input=false -auto-approve
    Assert-Ok "terraform destroy"
}
finally {
    Pop-Location
}

Write-Host "App stack removed. Only the core stack is running."
