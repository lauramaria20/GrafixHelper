[CmdletBinding(DefaultParameterSetName='Prepare')]
param(
    [Parameter(Mandatory, ParameterSetName='Prepare')][string]$PublisherTemplates,
    [Parameter(Mandatory, ParameterSetName='Prepare')][string]$SalixCabinet,
    [Parameter(Mandatory, ParameterSetName='Audit')][switch]$VerifyExisting,
    [Parameter(ParameterSetName='Audit')][string]$LaunchAlias,
    [Parameter(Mandatory)][string]$ScratchDirectory
)

$ErrorActionPreference = 'Stop'
if ([IntPtr]::Size -ne 4) {
    throw 'Run this test with 32-bit Windows PowerShell.'
}
$scratch = [IO.Path]::GetFullPath($ScratchDirectory)
if ($scratch -match '[;\r\n]') {
    throw 'Choose a destination without semicolons or newlines for the DAO connection strings.'
}

function Assert-FixturePath([string]$Path) {
    $item = Get-Item -LiteralPath $Path
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Unexpected reparse point in fixture: $Path"
    }
}

$salixEmptyTemplates = @{
    '210.GOL16' = '210'; 'a1.gol17' = 'a1'; 'A11.gol32' = 'a11'; 'A12.gol33' = 'a12'; 'a2.gol19' = 'a2'
    'anexa_3a.gol5' = 'anexa_3a'; 'anexa_3b.gol6' = 'anexa_3b'; 'anexa_3c.gol7' = 'anexa_3c'
    'cap1.gol8' = 'cap1'; 'cap2.gol14' = 'cap2'
}

function Initialize-FixtureMedia {
    if (Test-Path -LiteralPath $scratch) {
        throw 'Supply a new directory for the synthetic copies.'
    }
    $publisher = (Get-Item -LiteralPath $PublisherTemplates).FullName
    $cabinet = (Get-Item -LiteralPath $SalixCabinet).FullName
    if ((Get-FileHash -LiteralPath $cabinet).Hash -ne 'cec60fb87e6042cecf26e25685a4f2c3bb3282d1be6463a0919f08df6c3418be') {
        throw 'Unexpected Salix publisher cabinet.'
    }
    $media = @{
        'System.mdw' = '0edf1dc9e8457a856a4ec9aff4a52b59708f1c2fb12020a1132e6ebc8d971768'
        'Gestix10.mde' = 'bf9f1fb979a66c0ee9f21951dfe54d43222f9f8a1bf420d09054dfe0c0c3c638'
        'gestixBE.mdb' = '8419fd1853aa446dedc662695a2e5644f97f3246a9937b3d65f9276c07f71a10'
        'Contix10.mde' = '06759d8d2b2511277ad899e670775a4d377ba77bea06c9bd5062ecd5ac441c63'
        'contixBE.mdb' = '74ab6066fa5c9c3df720d361e6fae5aab8822a2280006b3c21d7a7b4b54f23b8'
        'Imobix10.mde' = '5e3d7d663e8a5b1089bc6b8237b3c502cb2085425f35a323f901320fb29d905e'
        'imobixBE.mdb' = '3a8bef56333944ec9a8f472bd0fc654a1ca8c3f6aaf7492aebe9603b450530aa'
        'Salix10.mde' = '888d9cf5d4027b6b6cbc560a3a8f6f41cd7c9c3aadea2874b2d98016dd082993'
        'salixBE.mdb' = '922239021a3dbe1a5f0eb54a1ac64d39626ea65e15ffb024a8a9575707346dea'
        'CLASIFIC.DBF' = '50b233558a29646b747b61fa65fc16b14d64eb22558158f20a4ab54cecc18a4c'
        'caen.dbf' = '78ea886efbe849eba07b1b637d1ff55a09dd2c50e015e7fdcf4e0b29336edc7a'
    }
    foreach ($file in $media.Keys) {
        if ((Get-FileHash -LiteralPath (Join-Path $publisher $file)).Hash -ne $media[$file]) {
            throw "Unexpected publisher file: $file"
        }
    }
    [void][IO.Directory]::CreateDirectory($scratch)
    foreach ($file in $media.Keys) {
        Copy-Item -LiteralPath (Join-Path $publisher $file) -Destination (Join-Path $scratch $file)
    }

    # Use the publisher's empty declaration schemas instead of its populated DBF copies.
    & "$env:SystemRoot\System32\expand.exe" '-F:*.gol*' $cabinet $scratch | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract the empty Salix declaration templates.' }
    foreach ($member in $salixEmptyTemplates.Keys) {
        $extracted = Join-Path $scratch $member
        $bytes = [IO.File]::ReadAllBytes($extracted)
        if ($bytes.Length -lt 32 -or $bytes[0] -ne 3 -or [BitConverter]::ToUInt32($bytes, 4) -ne 0) {
            throw "Expected an empty declaration template: $member"
        }
        $name = $salixEmptyTemplates[$member]
        Rename-Item -LiteralPath $extracted -NewName ($name + '.gol')
        Copy-Item -LiteralPath (Join-Path $scratch ($name + '.gol')) -Destination (Join-Path $scratch ($name + '.dbf'))
    }
}

$products = @(
    @{Name='Gestix'; Template='gestixBE.mdb'; CompanyTable='tblFirma'; Original='C:\Grafix\GestixDB\EX_GEST.MDB'; Links=22}
    @{Name='Contix'; Template='contixBE.mdb'; CompanyTable='tblDateFirme'; Original='C:\Grafix\ContixDB\GrafixSoft_c.mdb'; Links=15}
    @{Name='Imobix'; Template='imobixBE.mdb'; CompanyTable='tblFirma'; Original='C:\Grafix\ImobixDB\ex_imo.mdb'; Links=14}
    @{Name='Salix'; Template='salixBE.mdb'; CompanyTable='tblFirma'; Original='C:\Grafix\SalixDB\ex_sal.mdb'; Links=21}
)
$baselineFile = Join-Path $scratch 'grafix-fixture-baseline.json'
$baseline = @{}
$auditRoots = @($scratch)
if ($VerifyExisting) {
    Assert-FixturePath $scratch
    Assert-FixturePath $baselineFile
    if ($LaunchAlias) {
        $aliasDirectory = Get-Item -LiteralPath $LaunchAlias -Force
        $aliasTargets = @($aliasDirectory.Target)
        if ($aliasDirectory.LinkType -ne 'Junction' -or $aliasTargets.Count -ne 1 -or
            [IO.Path]::GetFullPath($aliasTargets[0]).TrimEnd('\') -ne $scratch.TrimEnd('\')) {
            throw 'The launch alias must be a junction that points directly to the synthetic fixture directory.'
        }
        $auditRoots += $aliasDirectory.FullName
    }
    $entries = Get-Content -LiteralPath $baselineFile -Raw | ConvertFrom-Json
    foreach ($entry in $entries) {
        if ($entry.frontend -notmatch '^[0-9a-f]{64}$' -or $entry.backend -notmatch '^[0-9a-f]{64}$') {
            throw 'Invalid fixture baseline.'
        }
        $baseline[$entry.application] = $entry
    }
    if ($baseline.Count -ne $products.Count) { throw 'Incomplete fixture baseline.' }
} else {
    Initialize-FixtureMedia
}

$workgroup = Join-Path $scratch 'System.mdw'
Assert-FixturePath $workgroup
$salixDbfs = @('caen.dbf', 'clasific.dbf') + @($salixEmptyTemplates.Values | ForEach-Object { $_ + '.dbf' })
$engine = New-Object -ComObject DAO.DBEngine.36
$engine.SystemDB = $workgroup
$session = $engine.Workspaces.Item(0)
try {
    $report = foreach ($product in $products) {
        $name = $product.Name
        $directory = Join-Path $scratch ($name + 'DB')
        $backPath = Join-Path $directory ([IO.Path]::GetFileName($product.Original))
        $frontPath = Join-Path $scratch ($name + '10.mde')
        $jetLink = ';DATABASE=' + $backPath
        $dbfLink = 'dBase IV;HDR=NO;IMEX=2;DATABASE=' + $scratch
        $acceptedJetLinks = foreach ($root in $auditRoots) {
            ';DATABASE=' + (Join-Path $root ($name + 'DB\' + [IO.Path]::GetFileName($product.Original)))
        }
        $acceptedDbfLinks = foreach ($root in $auditRoots) { 'dBase IV;HDR=NO;IMEX=2;DATABASE=' + $root }
        if (!$VerifyExisting) {
            [void][IO.Directory]::CreateDirectory($directory)
            Copy-Item -LiteralPath (Join-Path $scratch $product.Template) -Destination $backPath
            $back = $session.OpenDatabase($backPath, $true, $false)
            try {
                $back.Execute("UPDATE [$($product.CompanyTable)] SET Denumire='Firma fictiva $name', CodFiscal='RO980000016'", 128)
                if ($back.RecordsAffected -ne 1) { throw "Expected one company row in the $name fixture." }
            } finally {
                $back.Close()
            }

            $front = $session.OpenDatabase($frontPath, $true, $false)
            try {
                foreach ($table in $front.TableDefs) {
                    $connect = [string]$table.Connect
                    if (!$connect) { continue }
                    if ($connect -ieq (';DATABASE=' + $product.Original)) {
                        $table.Connect = $jetLink
                    } elseif ($name -eq 'Salix' -and $connect -ieq 'dBase IV;HDR=NO;IMEX=2;DATABASE=C:\Grafix') {
                        $table.Connect = $dbfLink
                    } else {
                        throw "Unexpected external link in ${name}: $($table.Name)"
                    }
                    $table.RefreshLink()
                }
            } finally {
                $front.Close()
            }
        }

        Assert-FixturePath $directory
        Assert-FixturePath $backPath
        Assert-FixturePath $frontPath
        $reopened = $session.OpenDatabase($frontPath, $false, $true)
        try {
            $verifiedTables = 0
            foreach ($table in $reopened.TableDefs) {
                $connect = [string]$table.Connect
                if (!$connect) { continue }
                if ($name -eq 'Salix' -and $connect -in $acceptedDbfLinks -and $table.SourceTableName -in $salixDbfs) {
                    Assert-FixturePath (Join-Path $scratch $table.SourceTableName)
                } elseif ($connect -notin $acceptedJetLinks) {
                    throw "Non-fixture link in ${name}: $($table.Name)"
                }
                $recordset = $reopened.OpenRecordset("SELECT * FROM [$($table.Name)] WHERE 1=0", 4)
                $recordset.Close()
                $verifiedTables++
            }
            if ($verifiedTables -ne $product.Links) { throw "Wrong link count for $name." }
            foreach ($query in $reopened.QueryDefs) {
                if ($query.Connect -or $query.SQL -match '(?i)[a-z]:\\|\\\\') {
                    throw "Unexpected external saved query in ${name}: $($query.Name)"
                }
            }
            $startupForm = [string]$reopened.Properties.Item('StartUpForm').Value
        } finally {
            $reopened.Close()
        }
        $frontHash = (Get-FileHash -LiteralPath $frontPath).Hash
        $backHash = (Get-FileHash -LiteralPath $backPath).Hash
        if (!$VerifyExisting) {
            $baseline[$name] = [pscustomobject]@{ application=$name; frontend=$frontHash; backend=$backHash }
        }
        if (!$baseline.ContainsKey($name)) { throw "Missing $name in fixture baseline." }
        [pscustomobject]@{
            application = $name
            frontend = $frontPath
            syntheticBackend = $backPath
            verifiedTables = $verifiedTables
            startupForm = $startupForm
            baselineFrontendSha256 = $baseline[$name].frontend
            currentFrontendSha256 = $frontHash
            baselineBackendSha256 = $baseline[$name].backend
            currentBackendSha256 = $backHash
        }
    }
    if (!$VerifyExisting) {
        ConvertTo-Json -InputObject @($baseline.Values) | Set-Content -LiteralPath $baselineFile -Encoding UTF8
    }
    [pscustomobject]@{
        scratchDirectory = $scratch
        launchAlias = $LaunchAlias
        workgroup = $workgroup
        applications = @($report)
        mode = $PSCmdlet.ParameterSetName
    } | ConvertTo-Json -Depth 4
} finally {
    $session.Close()
}
