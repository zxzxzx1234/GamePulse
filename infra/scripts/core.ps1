. "$PSScriptRoot\common.ps1"

$me = az ad signed-in-user show --query id -o tsv
Assert-Ok "Signed-in user lookup"

Push-Location "$Root\infra\core"
try {
    terraform init -input=false -backend-config="storage_account_name=$StorageName"
    Assert-Ok "terraform init"
    terraform apply -input=false -var "subscription_id=$SubId" -var "location=$Location" -var "suffix=$Suffix" -var "user_object_id=$me"
    Assert-Ok "terraform apply"
}
finally {
    Pop-Location
}

$hasKeySetting = az functionapp config appsettings list -g $CoreRg -n $CollectorName --query "length([?name=='AzureWebJobsStorage'])" -o tsv
if ($hasKeySetting -ne "0") {
    az functionapp config appsettings delete -g $CoreRg -n $CollectorName --setting-names AzureWebJobsStorage -o none
    Assert-Ok "Remove key-based AzureWebJobsStorage"
    Write-Host "Removed key-based AzureWebJobsStorage, the collector uses AzureWebJobsStorage__accountName"
}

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
