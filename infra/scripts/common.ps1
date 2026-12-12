$ErrorActionPreference = "Stop"

$Location = "swedencentral"
$CoreRg = "rg-gamepulse-core"
$AppRg = "rg-gamepulse-app"
$Root = Resolve-Path "$PSScriptRoot\..\.."
$env:AZURE_CONFIG_DIR = Join-Path $Root ".azure"
$env:AZURE_TOKEN_CREDENTIALS = "AzureCliCredential"

function Assert-Ok($what) {
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit code $LASTEXITCODE)" }
}

$SubId = az account show --query id -o tsv
if (-not $SubId) { throw "Not signed in. Run: az login" }
$Suffix = $SubId.Replace("-", "").Substring(0, 6)
$StorageName = "stgamepulse$Suffix"
$SbNamespace = "sb-gamepulse-$Suffix"
$CollectorName = "func-gamepulse-collector-$Suffix"
$WebName = "app-gamepulse-$Suffix"
$ProcessorName = "func-gamepulse-processor-$Suffix"
$SqlServer = "sql-gamepulse-$Suffix"
$SqlDb = "sqldb-gamepulse"
$env:ARM_SUBSCRIPTION_ID = $SubId

function Assert-MainBranch([switch]$Force) {
    if ($Force) {
        Write-Host "WARNING: -Force deploys the local checkout, not main" -ForegroundColor Yellow
        return
    }
    $branch = git -C $Root rev-parse --abbrev-ref HEAD
    $dirty = git -C $Root status --porcelain
    git -C $Root fetch origin main --quiet
    $head = git -C $Root rev-parse HEAD
    $main = git -C $Root rev-parse origin/main
    if ($branch -ne "main" -or $dirty -or $head -ne $main) {
        throw "Code is deployed only from a clean main that matches origin/main (now on '$branch'). Merge to main and let GitHub Actions deploy, or pass -Force to test this checkout on purpose."
    }
}

function Get-WebSecrets {
    $raw = dotnet user-secrets list --project "$Root\src\GamePulse.Web" --json | Out-String
    Assert-Ok "Read user-secrets"
    $json = $raw -replace '(?s)^.*?//BEGIN', '' -replace '//END.*$', ''
    $s = $json | ConvertFrom-Json
    foreach ($k in "AzureAd:TenantId", "AzureAd:ClientId", "AzureAd:ClientSecret") {
        if (-not $s.$k) { throw "user-secrets of GamePulse.Web has no $k" }
    }
    return $s
}

function Set-AppTfVars {
    $s = Get-WebSecrets
    $env:TF_VAR_subscription_id = $SubId
    $env:TF_VAR_location = $Location
    $env:TF_VAR_suffix = $Suffix
    $env:TF_VAR_user_object_id = az ad signed-in-user show --query id -o tsv
    Assert-Ok "Signed-in user lookup"
    $env:TF_VAR_entra_tenant_id = $s."AzureAd:TenantId"
    $env:TF_VAR_entra_client_id = $s."AzureAd:ClientId"
    $env:TF_VAR_entra_client_secret = $s."AzureAd:ClientSecret"
}

function Remove-KeyStorageSetting($rg, $name) {
    $has = az functionapp config appsettings list -g $rg -n $name --query "length([?name=='AzureWebJobsStorage'])" -o tsv
    if ($has -ne "0") {
        az functionapp config appsettings delete -g $rg -n $name --setting-names AzureWebJobsStorage -o none
        Assert-Ok "Remove key-based AzureWebJobsStorage on $name"
        Write-Host "Removed key-based AzureWebJobsStorage on $name"
    }
}

function New-DeployZip($project, $name) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $out = Join-Path $env:TEMP "gamepulse-$name"
    $zip = "$out.zip"
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    if (Test-Path $zip) { Remove-Item $zip -Force }
    dotnet publish "$Root\src\$project" -c Release -o $out | Out-Host
    Assert-Ok "dotnet publish $project"
    $archive = [System.IO.Compression.ZipFile]::Open($zip, "Create")
    try {
        foreach ($f in Get-ChildItem $out -Recurse -File -Force) {
            $rel = $f.FullName.Substring($out.Length + 1).Replace("\", "/")
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $rel)
        }
    }
    finally {
        $archive.Dispose()
    }
    return $zip
}

function Send-QueueMessage($queue, $body) {
    $token = az account get-access-token --resource https://servicebus.azure.net --query accessToken -o tsv
    Assert-Ok "Service Bus token"
    Invoke-RestMethod -Method Post -Uri "https://$SbNamespace.servicebus.windows.net/$queue/messages" `
        -Headers @{ Authorization = "Bearer $token" } -ContentType "application/json" -Body $body | Out-Null
}
