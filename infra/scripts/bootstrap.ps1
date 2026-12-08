. "$PSScriptRoot\common.ps1"

$providers = "Microsoft.Storage", "Microsoft.ServiceBus", "Microsoft.Web", "Microsoft.OperationalInsights",
    "Microsoft.Insights", "Microsoft.AlertsManagement", "Microsoft.Sql", "Microsoft.KeyVault", "Microsoft.Network"
foreach ($p in $providers) {
    Write-Host "Registering $p"
    az provider register -n $p --wait -o none
    Assert-Ok "Register $p"
}

Write-Host "Creating $CoreRg in $Location"
az group create -n $CoreRg -l $Location -o none
Assert-Ok "Resource group"

Write-Host "Creating storage account $StorageName"
az storage account create -n $StorageName -g $CoreRg -l $Location --sku Standard_LRS --kind StorageV2 `
    --min-tls-version TLS1_2 --allow-blob-public-access false --allow-shared-key-access false -o none
Assert-Ok "Storage account"

$me = az ad signed-in-user show --query id -o tsv
Assert-Ok "Signed-in user lookup"
$scope = az storage account show -n $StorageName -g $CoreRg --query id -o tsv
az role assignment create --assignee-object-id $me --assignee-principal-type User `
    --role "Storage Blob Data Contributor" --scope $scope -o none
Assert-Ok "Role assignment"

Write-Host "Creating container tfstate (role assignments can take a minute to apply)"
$ErrorActionPreference = "Continue"
for ($i = 1; $i -le 10; $i++) {
    az storage container create -n tfstate --account-name $StorageName --auth-mode login -o none 2>$null
    if ($LASTEXITCODE -eq 0) { break }
    Start-Sleep -Seconds 20
}
$ErrorActionPreference = "Stop"
Assert-Ok "Container tfstate"

Write-Host "Done. Next: infra\scripts\core.ps1"
