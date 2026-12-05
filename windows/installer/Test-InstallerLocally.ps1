[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Compiler,
    [string]$RuntimeVersion = '10.0.15',
    [string]$PreviousVersion = '0.2.4'
)

$ErrorActionPreference = 'Stop'
$id = [Guid]::NewGuid().ToString('N')
$root = Join-Path ([IO.Path]::GetTempPath()) "GrafixInstallerQA-$id"
$install = Join-Path $root 'app'
$registry = "HKCU:\Software\GrafixHelper\InstallerChecks\$id"
$exe = Join-Path $install 'GrafixHelper.exe'
$remove = Join-Path $install 'Dezinstaleaza.exe'
$links = @('Desktop','Start Menu' | ForEach-Object { Join-Path $root "$_\Asistent Grafix.lnk" })
if ((Test-Path -LiteralPath $root) -or (Test-Path -LiteralPath $registry)) {
    throw 'The generated QA installation identity is already in use.'
}
$workspace = Join-Path $root 'workspace'
New-Item -ItemType Directory -Path $workspace, (Join-Path $root 'Desktop'), (Join-Path $root 'Start Menu') -Force | Out-Null
$fixture = Join-Path $workspace 'synthetic-invoice.txt'
Set-Content -LiteralPath $fixture -Value 'Synthetic invoice fixture.' -Encoding UTF8
$fixtureHash = (Get-FileHash -LiteralPath $fixture).Hash
$project = Join-Path $PSScriptRoot '..\src\GrafixHelper.csproj'
$version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version
if ([version]$PreviousVersion -ge [version]$version) { throw 'The QA upgrade requires an earlier package version.' }

function Assert-QA([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Output "PASS $Message"
}

function Invoke-Package([string]$Path) {
    $process = Start-Process -FilePath $Path -ArgumentList '/S' -Wait -PassThru -WindowStyle Hidden
    Assert-QA ($process.ExitCode -eq 0) "$([IO.Path]::GetFileName($Path)) exited successfully"
}

function Assert-Installation([string]$Build, [string]$ExpectedVersion) {
    $published = Join-Path $Build 'payload\GrafixHelper.exe'
    Assert-QA ((Get-FileHash -LiteralPath $exe).Hash -eq (Get-FileHash -LiteralPath $published).Hash) 'Installed executable matches its payload'
    $bytes = [IO.File]::ReadAllBytes($exe)
    $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 60) + 4)
    Assert-QA ($machine -eq 0x14c) 'Installed executable is x86'
    $registration = Get-ItemProperty -LiteralPath $registry
    Assert-QA ($registration.DisplayVersion -eq $ExpectedVersion -and $registration.InstallLocation -eq $install) 'Installer registered the correct version and isolated location'
    $shell = New-Object -ComObject WScript.Shell
    foreach ($link in $links) {
        Assert-QA ((Test-Path -LiteralPath $link) -and $shell.CreateShortcut($link).TargetPath -eq $exe) 'Isolated shortcut points to the installed executable'
    }
    Assert-QA ((Get-FileHash -LiteralPath $fixture).Hash -eq $fixtureHash) 'Synthetic workspace data is intact'
}

$current = Join-Path $root 'current'
$previous = Join-Path $root 'previous'
$builder = Join-Path $PSScriptRoot 'Build-Installer.ps1'
try {
    & $builder -Compiler $Compiler -OutputDirectory $current -RuntimeVersion $RuntimeVersion -QaId $id
    & $builder -Compiler $Compiler -OutputDirectory $previous -RuntimeVersion $RuntimeVersion -QaId $id -QaVersion $PreviousVersion
    $setup = Join-Path $current "Asistent-Grafix-QA-$version.exe"
    $olderSetup = Join-Path $previous "Asistent-Grafix-QA-$PreviousVersion.exe"

    Invoke-Package $setup
    Assert-Installation $current $version
    Invoke-Package $remove
    Assert-QA (-not (Test-Path -LiteralPath $install)) 'Fresh install uninstalled cleanly'

    Invoke-Package $olderSetup
    Assert-Installation $previous $PreviousVersion
    Invoke-Package $setup
    Assert-Installation $current $version
    Invoke-Package $remove
    Assert-QA (-not (Test-Path -LiteralPath $install) -and -not (Test-Path -LiteralPath $registry)) 'Uninstall removed the isolated install and registration'
    Assert-QA (-not ($links | Where-Object { Test-Path -LiteralPath $_ })) 'Uninstall removed both isolated shortcuts'
    Assert-QA ((Get-FileHash -LiteralPath $fixture).Hash -eq $fixtureHash) 'Uninstall preserved synthetic workspace data'
    Write-Output "Local installer evidence: $root"
}
finally {
    if ((Test-Path -LiteralPath $remove) -and (Test-Path -LiteralPath $registry)) {
        Invoke-Package $remove
    }
}
