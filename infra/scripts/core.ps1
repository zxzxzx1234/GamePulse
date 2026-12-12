. "$PSScriptRoot\common.ps1"

$me = az ad signed-in-user show --query id -o tsv
Assert-Ok "Signed-in user lookup"

Push-Location "$Root\infra\core"
try {
    terraform init -input=false -backend-config="storage_account_name=$StorageName"
    Assert-Ok "terraform init"
    terraform apply -input=false -var "subscription_id=$SubId" -var "location=$Location" -var "suffix=$Suffix" -var "user_object_id=$me"
    Assert-Ok "terraform apply"
    $githubClientId = terraform output -raw github_client_id
}
finally {
    Pop-Location
}

Remove-KeyStorageSetting $CoreRg $CollectorName

$exists = az storage blob exists --account-name $StorageName -c config -n games.json --auth-mode login --query exists -o tsv
Assert-Ok "Check games.json"
if ($exists -ne "true") {
    az storage blob upload --account-name $StorageName -c config -n games.json -f "$Root\infra\core\games.json" --auth-mode login -o none
    Assert-Ok "Upload games.json"
    Write-Host "Uploaded config/games.json"
}
else {
    Write-Host "config/games.json already exists, left unchanged"
}

Write-Host ""
Write-Host "GitHub environment 'production' variables:"
Write-Host "  AZURE_CLIENT_ID       = $githubClientId"
Write-Host "  AZURE_TENANT_ID       = $(az account show --query tenantId -o tsv)"
Write-Host "  AZURE_SUBSCRIPTION_ID = $SubId"
