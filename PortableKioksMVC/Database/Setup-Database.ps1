[CmdletBinding()]
param(
    [string] $Server = '(localdb)\MSSQLLocalDB',
    [string] $SqlLogin,
    [switch] $TrustServerCertificate,
    [switch] $TestDatabase
)

$ErrorActionPreference = 'Stop'
$database = if ($TestDatabase) { 'portable_kiosk_mvc_test_db' } else { 'portable_kiosk_mvc_db' }
$options = @('-S', $Server, '-l', '10', '-b', '-f', '65001')
$options += if ($SqlLogin) { @('-U', $SqlLogin) } else { '-E' }
if ($TrustServerCertificate) { $options += '-C' }

function Invoke-SetupSql([string] $FileName) {
    $source = Join-Path $PSScriptRoot $FileName
    if (!$TestDatabase) {
        & sqlcmd @options -i $source
        if ($LASTEXITCODE -ne 0) { throw "SQL setup failed in $FileName." }
        return
    }

    $temporaryFile = Join-Path ([IO.Path]::GetTempPath()) ("portable-kiosk-mvc-" + [Guid]::NewGuid() + '.sql')
    try {
        $sql = [IO.File]::ReadAllText($source).Replace('portable_kiosk_mvc_db', $database)
        [IO.File]::WriteAllText($temporaryFile, $sql, [Text.UTF8Encoding]::new($true))
        & sqlcmd @options -i $temporaryFile
        if ($LASTEXITCODE -ne 0) { throw "SQL setup failed in $FileName." }
    }
    finally {
        Remove-Item -LiteralPath $temporaryFile -ErrorAction SilentlyContinue
    }
}

$existing = & sqlcmd @options -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN OBJECT_ID(N'$database.dbo.KioskSettings', N'U') IS NULL THEN 0 ELSE 1 END;"
if ($LASTEXITCODE -ne 0) { throw "Could not inspect the SQL Server instance at $Server." }
if (($existing -join '').Trim() -ne '1') { Invoke-SetupSql 'Schema.sql' }
Invoke-SetupSql 'InstallStoredProcedures.sql'
Invoke-SetupSql 'SeedCatalog.sql'
Write-Output "Provisioned $database."
