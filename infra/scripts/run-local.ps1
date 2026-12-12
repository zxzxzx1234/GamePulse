$ErrorActionPreference = "Stop"
$Root = Resolve-Path "$PSScriptRoot\..\.."
$env:AZURE_CONFIG_DIR = Join-Path $Root ".azure"
$env:AZURE_TOKEN_CREDENTIALS = "AzureCliCredential"

az account show -o none
if ($LASTEXITCODE -ne 0) { throw "Not signed in to Azure. Run: az login --tenant <tenant id>" }

Write-Host "Starting Azurite in a new window"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "azurite-blob --location `"$env:USERPROFILE\azurite`""

Write-Host "Starting the processor in a new window"
Start-Process powershell -WorkingDirectory "$Root\src\GamePulse.Processor" -ArgumentList "-NoExit", "-Command", "func start --port 7072"

Write-Host "Starting the web app on https://localhost:7180 (Ctrl+C to stop)"
Set-Location "$Root\src\GamePulse.Web"
dotnet run --launch-profile https
