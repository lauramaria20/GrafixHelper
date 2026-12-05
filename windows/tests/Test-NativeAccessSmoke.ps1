[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if ([IntPtr]::Size -ne 4) {
    throw 'Run this test with 32-bit Windows PowerShell.'
}
if (Get-Process MSACCESS -ErrorAction SilentlyContinue) {
    throw 'Close existing Access sessions before running this synthetic smoke test.'
}

$scratch = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) "grafix-access-smoke-$([Guid]::NewGuid())")).FullName
$databasePath = Join-Path $scratch 'synthetic.mdb'
$locale = ';LANGID=0x0409;CP=1252;COUNTRY=0'
$engine = $null
$access = $null
try {
    $engine = New-Object -ComObject DAO.DBEngine.36
    $fixture = $engine.CreateDatabase($databasePath, $locale, 64)
    try {
        $fixture.Execute('CREATE TABLE QaDocuments (DocumentName TEXT(80), Amount CURRENCY)', 128)
        $fixture.Execute("INSERT INTO QaDocuments (DocumentName, Amount) VALUES ('SYNTHETIC-001', 12.50)", 128)
    } finally {
        $fixture.Close()
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($fixture)
    }

    $access = New-Object -ComObject Access.Application
    $version = [string]$access.Version
    $access.OpenCurrentDatabase($databasePath, $true)
    try {
        $database = $access.CurrentDb()
        try {
            if ([IO.Path]::GetFullPath([string]$database.Name) -ne $databasePath) {
                throw 'Access did not open the synthetic database.'
            }
            $database.Execute("INSERT INTO QaDocuments (DocumentName, Amount) VALUES ('SYNTHETIC-002', 5.25)", 128)
        } finally {
            $database.Close()
            [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($database)
        }
    } finally {
        $access.CloseCurrentDatabase()
    }
    $access.Quit(2)
    [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($access)
    $access = $null

    $verified = $engine.OpenDatabase($databasePath, $false, $true)
    try {
        $result = $verified.OpenRecordset('SELECT COUNT(*) AS RowCount, SUM(Amount) AS Total FROM QaDocuments', 4)
        try {
            $rows = $result.Fields.Item('RowCount').Value
            $total = $result.Fields.Item('Total').Value
            if ($rows -ne 2 -or $total -ne 17.75) {
                throw 'The expected synthetic write was not persisted by Access.'
            }
        } finally {
            $result.Close()
            [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($result)
        }
    } finally {
        $verified.Close()
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($verified)
    }

    [pscustomobject]@{
        AccessVersion = $version
        PowerShellBits = [IntPtr]::Size * 8
        PersistedRows = $rows
        PersistedTotal = $total
    } | ConvertTo-Json -Compress
} finally {
    if ($null -ne $access) {
        $access.Quit(2)
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($access)
    }
    if ($null -ne $engine) {
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($engine)
    }
    if (Test-Path -LiteralPath $databasePath) {
        Remove-Item -LiteralPath $databasePath
    }
    if (!(Get-ChildItem -LiteralPath $scratch -Force)) {
        Remove-Item -LiteralPath $scratch
    }
}
