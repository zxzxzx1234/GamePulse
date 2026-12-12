. "$PSScriptRoot\common.ps1"

$fqdn = "$SqlServer.database.windows.net"
$script = Join-Path $env:TEMP "gamepulse-migrate.sql"

Write-Host "Generating the idempotent migration script"
dotnet tool restore | Out-Null
dotnet tool run dotnet-ef migrations script --idempotent --project "$Root\src\GamePulse.Core" --startup-project "$Root\src\GamePulse.Web" -o $script
Assert-Ok "EF migration script"

$webSp = az webapp identity show -g $AppRg -n $WebName --query principalId -o tsv
Assert-Ok "Web identity"
$funcSp = az functionapp identity show -g $AppRg -n $ProcessorName --query principalId -o tsv
Assert-Ok "Processor identity"
$users = @(
    @{ Name = $WebName; ClientId = (az ad sp show --id $webSp --query appId -o tsv) },
    @{ Name = $ProcessorName; ClientId = (az ad sp show --id $funcSp --query appId -o tsv) }
)
foreach ($u in $users) { if (-not $u.ClientId) { throw "No client id for $($u.Name)" } }

$ip = (Invoke-RestMethod -Uri "https://api.ipify.org").Trim()
Write-Host "Opening $SqlServer to $ip only"
az sql server update -g $AppRg -n $SqlServer --enable-public-network true -o none
Assert-Ok "Enable public network"
try {
    az sql server firewall-rule create -g $AppRg -s $SqlServer -n db-init --start-ip-address $ip --end-ip-address $ip -o none
    Assert-Ok "Firewall rule"

    $token = az account get-access-token --resource https://database.windows.net/ --query accessToken -o tsv
    Assert-Ok "SQL token"
    $cn = New-Object System.Data.SqlClient.SqlConnection("Server=tcp:$fqdn,1433;Database=$SqlDb;Encrypt=True;TrustServerCertificate=False;Connect Timeout=60")
    $cn.AccessToken = $token
    for ($i = 1; $i -le 8; $i++) {
        try { $cn.Open(); break }
        catch {
            if ($i -eq 8) { throw }
            Write-Host "SQL not reachable yet (firewall or database resuming), retry $i"
            Start-Sleep -Seconds 15
        }
    }

    function Invoke-Sql($sql) {
        $cmd = $cn.CreateCommand()
        $cmd.CommandText = $sql
        $cmd.CommandTimeout = 180
        [void]$cmd.ExecuteNonQuery()
    }

    try {
        Write-Host "Applying migrations"
        $batches = (Get-Content $script -Raw) -split '(?m)^\s*GO\s*$' | Where-Object { $_.Trim() }
        foreach ($b in $batches) { Invoke-Sql $b }

        foreach ($u in $users) {
            Write-Host "Granting $($u.Name) read and write"
            Invoke-Sql @"
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$($u.Name)')
BEGIN
    DECLARE @sql nvarchar(max) = N'CREATE USER [$($u.Name)] WITH SID = '
        + CONVERT(nvarchar(100), CONVERT(varbinary(16), CAST(N'$($u.ClientId)' AS uniqueidentifier)), 1) + N', TYPE = E';
    EXEC (@sql);
END;
ALTER ROLE db_datareader ADD MEMBER [$($u.Name)];
ALTER ROLE db_datawriter ADD MEMBER [$($u.Name)];
"@
        }
    }
    finally {
        $cn.Dispose()
    }
}
finally {
    $ErrorActionPreference = "Continue"
    Write-Host "Closing $SqlServer to the internet again"
    az sql server firewall-rule delete -g $AppRg -s $SqlServer -n db-init -o none
    az sql server update -g $AppRg -n $SqlServer --enable-public-network false -o none
    if ($LASTEXITCODE -ne 0) { Write-Host "WARNING: public access is still enabled on $SqlServer, run: az sql server update -g $AppRg -n $SqlServer --enable-public-network false" -ForegroundColor Red }
    $ErrorActionPreference = "Stop"
}
Write-Host "Database ready"
