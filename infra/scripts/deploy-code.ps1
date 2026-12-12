param(
    [ValidateSet("collector", "processor", "web")]
    [string[]]$Apps = @("collector", "processor", "web"),
    [switch]$Force
)

. "$PSScriptRoot\common.ps1"
Assert-MainBranch -Force:$Force

if ($Apps -contains "collector") {
    $zip = New-DeployZip "GamePulse.Collector" "collector"
    Write-Host "Deploying collector to $CollectorName"
    az functionapp deployment source config-zip -g $CoreRg -n $CollectorName --src $zip -o none
    Assert-Ok "Collector deploy"
}

$appUp = (az group exists -n $AppRg) -eq "true"
if (-not $appUp -and ($Apps -contains "processor" -or $Apps -contains "web")) {
    Write-Host "$AppRg does not exist, skipping processor and web (run up.ps1 first)"
    exit 0
}

if ($Apps -contains "processor") {
    $zip = New-DeployZip "GamePulse.Processor" "processor"
    Write-Host "Deploying processor to $ProcessorName"
    az functionapp deployment source config-zip -g $AppRg -n $ProcessorName --src $zip -o none
    Assert-Ok "Processor deploy"
}

if ($Apps -contains "web") {
    $zip = New-DeployZip "GamePulse.Web" "web"
    Write-Host "Deploying web app to $WebName"
    az webapp deploy -g $AppRg -n $WebName --src-path $zip --type zip -o none
    Assert-Ok "Web deploy"
}

Write-Host "Deployed: $($Apps -join ', ')"
