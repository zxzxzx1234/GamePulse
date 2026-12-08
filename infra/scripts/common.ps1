$ErrorActionPreference = "Stop"

$Location = "swedencentral"
$CoreRg = "rg-gamepulse-core"
$Root = Resolve-Path "$PSScriptRoot\..\.."
$env:AZURE_CONFIG_DIR = Join-Path $Root ".azure"

function Assert-Ok($what) {
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit code $LASTEXITCODE)" }
}

$SubId = az account show --query id -o tsv
if (-not $SubId) { throw "Not signed in. Run: az login" }
$Suffix = $SubId.Replace("-", "").Substring(0, 6)
$StorageName = "stgamepulse$Suffix"
$SbNamespace = "sb-gamepulse-$Suffix"
$CollectorName = "func-gamepulse-collector-$Suffix"
$env:ARM_SUBSCRIPTION_ID = $SubId
