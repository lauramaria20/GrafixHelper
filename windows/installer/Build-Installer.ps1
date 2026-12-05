[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$RuntimeVersion = '10.0.15',
    [string]$Dotnet = 'dotnet',
    [ValidatePattern('^[a-f0-9]{32}$')][string]$QaId,
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$QaVersion
)

$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent $PSScriptRoot
$project = Join-Path $source 'src\GrafixHelper.csproj'
$compilerPath = (Get-Item -LiteralPath $Compiler).FullName
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Choose a new installer build directory.' }
New-Item -Type Directory -Path $output | Out-Null
$payload = Join-Path $output 'payload'
$version = ([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
if ($QaVersion -and -not $QaId) { throw 'A version override requires an isolated QA installer.' }
if ($QaVersion) { $version = $QaVersion }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use a three-part app version.' }

$icon = Join-Path $source 'src\Assets\AsistentGrafix.ico'
if (-not (Test-Path -LiteralPath $icon -PathType Leaf)) { throw 'Generate src/Assets with installer/make-icon.py first.' }
& $Dotnet restore $project --configfile (Join-Path $source 'NuGet.Config') -r win-x86 -p:SelfContained=true "-p:RuntimeFrameworkVersion=$RuntimeVersion"
if ($LASTEXITCODE -ne 0) { throw '.NET restore failed.' }
& $Dotnet publish $project -c Release -r win-x86 --self-contained true --no-restore "-p:RuntimeFrameworkVersion=$RuntimeVersion" "-p:Version=$version" -p:DebugType=none -o $payload
if ($LASTEXITCODE -ne 0) { throw '.NET publish failed.' }

$items = @(Get-ChildItem -LiteralPath $payload -Recurse -Force)
$files = @($items | Where-Object { -not $_.PSIsContainer })
$dirs = @($items | Where-Object PSIsContainer | Sort-Object { $_.FullName.Length } -Descending)
$removeFiles = Join-Path $output 'remove-files.nsh'
$removeDirs = Join-Path $output 'remove-dirs.nsh'
$removeLegacy = Join-Path $output 'remove-legacy.nsh'
foreach ($item in $items) {
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected payload link: $($item.Name)" }
    $relative = $item.FullName.Substring($payload.Length + 1)
    if ($relative -match '["$`\r\n]') { throw "Invalid installer payload filename: $relative" }
}
$files | ForEach-Object { 'Delete "$INSTDIR\' + $_.FullName.Substring($payload.Length + 1) + '"' } |
    Set-Content -LiteralPath $removeFiles -Encoding UTF8
$directories = @($dirs | ForEach-Object { 'RMDir "$INSTDIR\' + $_.FullName.Substring($payload.Length + 1) + '"' })
Set-Content -LiteralPath $removeDirs -Value $directories -Encoding UTF8

# Paths published by the v0.2.1 installer. Local data lives outside the install directory.
$legacyFiles = @(
    'mscordaccore_x86_x86_8.0.3326.52219.dll',
    'Microsoft.VisualBasic.Forms.dll', 'System.Design.dll', 'System.Drawing.Design.dll',
    'System.Windows.Forms.Design.dll', 'System.Windows.Forms.Design.Editors.dll',
    'System.Windows.Forms.dll', 'System.Windows.Forms.Primitives.dll', 'WindowsFormsIntegration.dll'
)
$legacyResourceNames = @(
    'Microsoft.VisualBasic.Forms', 'System.Windows.Forms.Design', 'System.Windows.Forms.Primitives',
    'System.Windows.Forms', 'WindowsFormsIntegration'
)
foreach ($culture in 'cs','de','es','fr','it','ja','ko','pl','pt-BR','ru','tr','zh-Hans','zh-Hant') {
    $legacyFiles += $legacyResourceNames | ForEach-Object { "$culture\$_.resources.dll" }
}
$legacyCommands = foreach ($name in $legacyFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $payload $name))) {
        '  ${If} ${FileExists} "$INSTDIR\' + $name + '"'
        '    Delete "$INSTDIR\' + $name + '"'
        '  ${EndIf}'
    }
}
Set-Content -LiteralPath $removeLegacy -Value @($legacyCommands) -Encoding UTF8

$kilobytes = [int][Math]::Ceiling(($files | Measure-Object Length -Sum).Sum / 1KB)
$setupName = if ($QaId) { "Asistent-Grafix-QA-$version.exe" } else { "Asistent-Grafix-Setup-$version.exe" }
$setup = Join-Path $output $setupName
$compilerArgs = @(
    '/INPUTCHARSET', 'UTF8', '/V2',
    "/DAPP_VERSION=$version", "/DICON_FILE=$icon", "/DPAYLOAD_DIR=$payload", "/DPAYLOAD_KB=$kilobytes",
    "/DREMOVE_FILES=$removeFiles", "/DREMOVE_DIRS=$removeDirs", "/DREMOVE_LEGACY=$removeLegacy", "/DSETUP_OUTPUT=$setup"
)
if ($QaId) { $compilerArgs += "/DQA_ID=$QaId" }
$compilerArgs += Join-Path $PSScriptRoot 'AsistentGrafix.nsi'
& $compilerPath @compilerArgs
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $setup)) { throw 'NSIS compilation failed.' }
Get-Item -LiteralPath $setup
