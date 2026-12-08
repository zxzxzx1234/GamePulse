. "$PSScriptRoot\common.ps1"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$out = Join-Path $env:TEMP "gamepulse-collector"
$zip = "$out.zip"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }

dotnet publish "$Root\src\GamePulse.Collector" -c Release -o $out
Assert-Ok "dotnet publish collector"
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

Write-Host "Deploying collector to $CollectorName"
az functionapp deployment source config-zip -g $CoreRg -n $CollectorName --src $zip -o none
Assert-Ok "Collector deploy"
Write-Host "Collector deployed"
