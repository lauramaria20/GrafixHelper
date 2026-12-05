[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublisherTemplates,
    [Parameter(Mandatory)][string]$Probe,
    [Parameter(Mandatory)][string]$ScratchDirectory
)
$ErrorActionPreference = 'Stop'
if ([IntPtr]::Size -ne 4) { throw 'Run with 32-bit Windows PowerShell.' }
if (Test-Path -LiteralPath $ScratchDirectory) { throw 'Supply a new scratch directory for fake companies.' }
$root = (New-Item -ItemType Directory -Path $ScratchDirectory).FullName
$workgroup = Join-Path $root 'System.mdw'
$sourceWorkgroup = Join-Path $PublisherTemplates 'System.mdw'
if ((Get-FileHash -LiteralPath $sourceWorkgroup).Hash -ne '0EDF1DC9E8457A856A4EC9AFF4A52B59708F1C2FB12020A1132E6EBC8D971768') {
    throw 'Wrong publisher workgroup.'
}
Copy-Item -LiteralPath $sourceWorkgroup -Destination $workgroup
$fixtures = @(
    @{ App='Gestix'; Table='tblFirma'; File='gestixBE.mdb'; Digest='8419FD1853AA446DEDC662695A2E5644F97F3246A9937B3D65F9276C07F71A10' },
    @{ App='Contix'; Table='tblDateFirme'; File='contixBE.mdb'; Digest='74AB6066FA5C9C3DF720D361E6FAE5AAB8822A2280006B3C21D7A7B4B54F23B8' },
    @{ App='Imobix'; Table='tblFirma'; File='imobixBE.mdb' },
    @{ App='Salix'; Table='tblFirma'; File='salixBE.mdb' }
)
$manifest = Get-Content -LiteralPath (Join-Path $PublisherTemplates 'portable-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$engine = New-Object -ComObject DAO.DBEngine.36
$engine.SystemDB = $workgroup
$session = $engine.Workspaces.Item(0)
$paths = @{}
try {
    foreach ($fixture in $fixtures) {
        $source = Join-Path $PublisherTemplates $fixture.File
        $expected = ($manifest.files | Where-Object file -eq $fixture.File).sha256
        if (-not $expected -or (Get-FileHash -LiteralPath $source).Hash -ne $expected -or
            ($fixture.Digest -and $expected -ne $fixture.Digest)) { throw "Wrong publisher template for $($fixture.App)." }
        $folder = (New-Item -ItemType Directory -Path (Join-Path $root ($fixture.App+'DB'))).FullName
        $dbPath = Join-Path $folder 'firma-demonstrativa.mdb'
        Copy-Item -LiteralPath $source -Destination $dbPath
        $paths[$fixture.App] = $dbPath
        $db = $session.OpenDatabase($dbPath,$true,$false)
        try {
            $db.Execute("UPDATE [$($fixture.Table)] SET Denumire='Firma fictiva $($fixture.App)', CodFiscal='RO980000016'",128)
            if ($db.RecordsAffected -ne 1) { throw 'Expected one company row in the fixture.' }
        } finally { $db.Close() }
    }
} finally { $session.Close() }
$second = Join-Path (Split-Path -Parent $paths.Gestix) 'aceeasi-firma-alt-an.mdb'
Copy-Item -LiteralPath $paths.Gestix -Destination $second
Copy-Item -LiteralPath $paths.Contix -Destination (Join-Path (Split-Path -Parent $paths.Gestix) 'contix-copied-here.mdb')
$duplicates = @($paths.Gestix, $second)

$report = @()
foreach ($fixture in $fixtures) {
    $path = $paths[$fixture.App]
    $before = (Get-FileHash -LiteralPath $path).Hash
    $output = & $Probe --database-probe $fixture.App $path $workgroup
    if ($LASTEXITCODE -ne 0) { throw "Probe failed for $($fixture.App)." }
    $result = $output[-1] | ConvertFrom-Json
    if ($result.Cui -ne '980000016' -or $result.Company -ne "Firma fictiva $($fixture.App)" -or
        (Get-FileHash -LiteralPath $path).Hash -ne $before) { throw "Read-only validation failed for $($fixture.App)." }
    $report += [pscustomobject]@{ application=$fixture.App; company=$result.Company; cui=$result.Cui; databaseUnchanged=$true }
}
$target = Join-Path $root 'MSACCESS.EXE'
$productLauncher = Join-Path $root 'GrafixLauncher.exe'
$frontend = Join-Path $root 'Gestix10.mde'
Set-Content -LiteralPath $target -Value 'Shortcut test marker. Never launched.'
Set-Content -LiteralPath $productLauncher -Value 'Executable discovery marker. Never launched.'
Set-Content -LiteralPath $frontend -Value 'Shortcut test marker. Never launched.'
$linkPath = Join-Path $root 'Gestix.lnk'
$link = (New-Object -ComObject WScript.Shell).CreateShortcut($linkPath)
$link.TargetPath = $target
$link.Arguments = '"' + $frontend + '" /runtime /wrkgrp "' + $workgroup + '"'
$link.WorkingDirectory = $root
$link.Save()
$out = & $Probe --discovery-probe Gestix $linkPath
if ($LASTEXITCODE -ne 0) { throw 'Discovery probe failed.' }
$found = ConvertFrom-Json -InputObject ([string]$out)
if ($found.Count -ne 2 -or @($found | Where-Object { $_.Path -notin $duplicates }).Count -gt 0 -or
    @($found | Where-Object { $_.Workgroup -ne $workgroup }).Count -gt 0) {
    throw 'Shortcut discovery did not identify the two separate Gestix databases.'
}
foreach ($fixture in $fixtures) {
    $out = & $Probe --discovery-probe $fixture.App $productLauncher
    if ($LASTEXITCODE -ne 0) { throw "Executable discovery failed for $($fixture.App)." }
    $foundFromExe = ConvertFrom-Json -InputObject ([string]$out)
    if ($paths[$fixture.App] -notin $foundFromExe.Path -or
        @($foundFromExe | Where-Object { $_.Workgroup -ne $workgroup }).Count -gt 0) {
        throw "Executable discovery missed the company database or its workgroup for $($fixture.App)."
    }
}
[pscustomobject]@{
    identityChecks=$report
    shortcutSearchFound=$found.Count
    sameCuiDifferentFiles=$true
    wrongApplicationExcluded=$true
    executableDiscoveryVerified=$fixtures.App
} | ConvertTo-Json -Depth 5
