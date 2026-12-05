param(
    [string] $Source = 'D:\Grafix',
    [Parameter(Mandatory=$true)] [string] $OutputFile,
    [switch] $IncludeQuerySql
)

$ErrorActionPreference = 'Stop'
if ([IntPtr]::Size -ne 4) {
    throw 'Run this script with the 32-bit Windows PowerShell and Microsoft DAO 3.6.'
}

function Read-Field($Field) {
    [ordered]@{ name = $Field.Name; typeCode = [int]$Field.Type; size = [int]$Field.Size;
        attributes = [long]$Field.Attributes; required = [bool]$Field.Required }
}

function Read-Link($Table) {
    $connection = [string]$Table.Connect
    # Catalog records carry the last selected company path. Retain the link role and alias.
    $directory = [regex]::Match($connection, '(?i)[\\/](ContixDB|GestixDB|ImobixDB|SalixDB)[\\/]')
    $asset = [regex]::Match($connection, '(?i)[\\/](Utils\.mde|ex_imo\.mdb)(?:;|$)')
    $class = if ($directory.Success) { $directory.Groups[1].Value } elseif ($asset.Success) { $asset.Groups[1].Value } else { 'other' }
    [ordered]@{ targetClass = $class; example = if ($asset.Success) { $asset.Groups[1].Value }; sourceTable = $Table.SourceTableName }
}

function Read-Catalog($Db, $IncludeSql) {
    $tables = @(foreach ($table in $Db.TableDefs) {
        if ($table.Name -like 'MSys*') { continue }
        $link = $null
        $fields = $null
        $indexes = $null
        $fieldError = $null
        $indexError = $null
        if ($table.Connect) { $link = Read-Link $table }
        else {
            try { $fields = @(foreach ($field in $table.Fields) { Read-Field $field }) }
            catch { $fieldError = $_.Exception.Message; $fields = $null }
            if (!$fieldError -and !$fields.Count) {
                $fieldError = 'DAO returned no accessible field definitions for this local table.'
                $fields = $null
            }
            try {
                $indexes = @(foreach ($index in $table.Indexes) {
                    [ordered]@{ name = $index.Name; primary = [bool]$index.Primary; unique = [bool]$index.Unique;
                        fields = @(foreach ($field in $index.Fields) { $field.Name }) }
                })
            } catch { $indexError = $_.Exception.Message; $indexes = $null }
        }
        $entry = [ordered]@{ name = $table.Name; attributes = [long]$table.Attributes; link = $link; fields = $fields; indexes = $indexes }
        if ($fieldError) { $entry.fieldError = $fieldError }
        if ($indexError) { $entry.indexError = $indexError }
        $entry
    })
    $queries = @(foreach ($query in $Db.QueryDefs) {
        $entry = [ordered]@{ name = $query.Name; typeCode = [int]$query.Type; internal = $query.Name.StartsWith('~') }
        if ($IncludeSql) {
            try { $entry.sql = [string]$query.SQL }
            catch { $entry.sqlError = $_.Exception.Message }
        }
        $entry
    })
    $objects = [ordered]@{}
    foreach ($name in 'Forms','Reports','Modules','Scripts','DataAccessPages') {
        $container = $Db.Containers | Where-Object { $_.Name -eq $name }
        $objects[$name] = if ($null -ne $container) { ,@(foreach ($document in $container.Documents) { $document.Name }) }
    }
    $relations = @(foreach ($relation in $Db.Relations) {
        if ($relation.Table -like 'MSys*' -or $relation.ForeignTable -like 'MSys*') { continue }
        [ordered]@{ name = $relation.Name; table = $relation.Table; foreignTable = $relation.ForeignTable;
            attributes = [long]$relation.Attributes; fields = @(foreach ($field in $relation.Fields) {
                [ordered]@{ name = $field.Name; foreignName = $field.ForeignName }
            }) }
    })
    $properties = [ordered]@{}
    foreach ($property in $Db.Properties) {
        if ($property.Name -in ('AccessVersion','AppTitle','StartUpForm','StartUpMenuBar','StartUpShowDBWindow',
            'StartUpShowStatusBar','AllowShortcutMenus','AllowFullMenus','MDE')) {
            $properties[$property.Name] = $property.Value
        }
    }
    [ordered]@{ jetVersion = $Db.Version; properties = $properties; tables = $tables; queries = $queries; objects = $objects; relations = $relations }
}

$selected = @('Contix10.mde','Gestix10.mde','Imobix10.mde','Salix10.mde',
    'contixBE.mdb','gestixBE.mdb','ImobixBE.mdb','salixBE.mdb','Utils.mde',
    'Contix10_Backup.mdb','Gestix10_Backup.mdb','Contix10_Backup.mde','Gestix10_Backup.mde',
    'Contix10 - Copy.mde','Contix10 v4.6.mde','Contix10 v4.7.mde','Contix10 v4.9.mde','Gestix10 v6.3.mde',
    'Imobix10 pana la 01 ian 2024.mde','Salix10 pana la ian 2024.mde','Salix10 v6.0.mde','Salix10 v6.3.mde',
    'contixBE2015.mdb','gestixBE1.mdb','salixBE pana la ian 2024.mdb',
    'Update_Contix.mde','Update_Contix2015.mde','Update_Gestix.mde','Update_Imobix.mde','Update_Salix.mde','Upd_Salix10.mdb','Upd_Salix10.mde')
$bulk = 'GRAFIX BULK INSTALL'
$selected += @('Contix10.mde','Gestix10.mde','Imobix10.mde','Salix10.mde',
    'contixBE.mdb','gestixBE.mdb','imobixBE.mdb','salixBE.mdb','EX_CONT.MDB','EX_GEST.MDB','ex_imo.mdb','EX_SAL.MDB',
    'Upd_Contix10.mdb','Upd_Gestix10.mdb','Upd_Imobix10.mdb','Upd_Salix10.mdb') | ForEach-Object { Join-Path $bulk $_ }

$root = (Resolve-Path -LiteralPath $Source).Path
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('grafix-catalog-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($scratch)
$engine = $null
try {
    $engine = New-Object -ComObject DAO.DBEngine.36
    $inventory = @(foreach ($name in $selected) {
        $file = Get-Item -LiteralPath (Join-Path $root $name) -ErrorAction SilentlyContinue
        if (!$file) { [ordered]@{ path = $name; status = 'missing' }; continue }
        $copy = Join-Path $scratch $file.Name
        $db = $null
        $digest = $null
        try {
            Copy-Item -LiteralPath $file.FullName -Destination $copy
            $digest = (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($digest -ne (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()) {
                throw 'Source and scratch digests differ.'
            }
            $db = $engine.OpenDatabase($copy, $false, $true)
            [ordered]@{ path = $name; bytes = $file.Length; sha256 = $digest; status = 'ok';
                catalog = Read-Catalog $db $IncludeQuerySql }
        } catch {
            $reason = $_.Exception.Message.Replace($copy, $name)
            [ordered]@{ path = $name; bytes = $file.Length; sha256 = $digest; status = 'error'; reason = $reason }
        } finally {
            if ($null -ne $db) { $db.Close() }
            if ([IO.File]::Exists($copy)) { [IO.File]::Delete($copy) }
        }
    })
    [ordered]@{ method = 'DAO catalogs of digest-matched scratch copies, opened read-only'; source = $root;
        engine = 'DAO ' + $engine.Version; querySqlIncluded = [bool]$IncludeQuerySql; artifacts = $inventory } |
        ConvertTo-Json -Depth 15 -Compress | Set-Content -LiteralPath $OutputFile -Encoding UTF8
} finally {
    if ($null -ne $engine) { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($engine) }
    [IO.Directory]::Delete($scratch, $false)
}
