[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$PreviousSetup,
    [Parameter(Mandatory)][string]$ExpectedAppHash,
    [Parameter(Mandatory)][string]$ExpectedRuntime,
    [Parameter(Mandatory)][string]$Report,
    [string]$Version = '0.2.5',
    [string]$PreviousVersion = '0.2.4'
)

$ErrorActionPreference = 'Stop'
trap {
    $_.ToString() + [Environment]::NewLine + $_.ScriptStackTrace |
        Set-Content -LiteralPath "$Report.error.txt" -Encoding UTF8
    exit 1
}
if ($env:COMPUTERNAME -ne 'ACCOUNTING-LAB' -or @(Get-NetAdapter -Physical -ErrorAction SilentlyContinue).Count) {
    throw 'Run this fixture only in the isolated Accounting Lab guest.'
}
if ([Environment]::Is64BitProcess) {
    throw 'Use 32-bit PowerShell (SysWOW64) to inspect the installed x86 app process.'
}
$install = Join-Path $env:LOCALAPPDATA 'Programs\Asistent Grafix'
$data = Join-Path $env:LOCALAPPDATA 'GrafixHelper'
$exe = Join-Path $install 'GrafixHelper.exe'
$remove = Join-Path $install 'Dezinstaleaza.exe'
$registry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AsistentGrafix'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Asistent Grafix.lnk'
$start = Join-Path ([Environment]::GetFolderPath('Programs')) 'Asistent Grafix.lnk'
$record = Join-Path $data 'dosar.json'
$source = Join-Path $data 'demo-original.txt'
$workspace = Join-Path (Split-Path -Parent $Report) ([IO.Path]::GetFileNameWithoutExtension($Report) + '-workspace')
foreach ($path in $install,$registry,$desktop,$start,$workspace,$Report) {
    if (Test-Path -LiteralPath $path) { throw "Expected an unused lab test path at $path" }
}
New-Item -ItemType Directory -Path $data -Force | Out-Null
$fixtures = @{
    $record = '{"Documents":[],"Settings":{"Company":"Firma fictivă instalare"}}'
    $source = 'Synthetic document retained across installation.'
}
$expectedData = @{}
foreach ($file in $fixtures.Keys) {
    if (Test-Path -LiteralPath $file) {
        if ((Get-Content -LiteralPath $file -Raw).TrimEnd() -cne $fixtures[$file]) { throw "Unexpected data at $file" }
    } else {
        Set-Content -LiteralPath $file -Encoding UTF8 -Value $fixtures[$file]
    }
    $expectedData[$file] = (Get-FileHash -LiteralPath $file).Hash
}
$checklist = [System.Collections.Generic.List[string]]::new()

function Confirm-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    $checklist.Add($Message)
}

function Confirm-Data {
    foreach ($file in $expectedData.Keys) {
        if ((Get-FileHash -LiteralPath $file).Hash -ne $expectedData[$file]) { throw "Lab data changed: $file" }
    }
}

function Start-Setup([string]$Installer) {
    $result = Start-Process -FilePath $Installer -ArgumentList '/S' -PassThru -Wait -WindowStyle Hidden
    if ($result.ExitCode -ne 0) { throw "Installer exited with code $($result.ExitCode)." }
}

function Confirm-AppLaunch([string]$WorkFolder) {
    $app = Start-Process -FilePath $exe -ArgumentList ('--workspace "' + $WorkFolder + '"') -PassThru
    try {
        $timeout = [Diagnostics.Stopwatch]::StartNew()
        do {
            Start-Sleep -Milliseconds 250
            $app.Refresh()
        } until ($app.HasExited -or $app.MainWindowTitle -eq 'Asistent Grafix' -or $timeout.Elapsed.TotalSeconds -ge 25)
        Confirm-Condition (-not $app.HasExited -and $app.MainWindowTitle -eq 'Asistent Grafix') 'The installed desktop window opened offline.'
        $modules = @($app.Modules)
        foreach ($module in 'coreclr.dll','wpfgfx_cor3.dll') {
            if (-not ($modules | Where-Object FileName -eq (Join-Path $install $module))) {
                throw "Did not find the packaged $module in the loaded modules: $($modules.ModuleName -join ', ')."
            }
            $checklist.Add("Loaded $module from the installer payload.")
        }
        $hostVersion = (Get-Item -LiteralPath (Join-Path $install 'hostfxr.dll')).VersionInfo.ProductVersion
        Confirm-Condition (($hostVersion -split ' ')[0] -eq $ExpectedRuntime) "The loaded runtime is from the bundled .NET $ExpectedRuntime installation."
        $modules | Where-Object { $_.ModuleName -match '^(vcruntime|msvcp|ucrtbase)' } | ForEach-Object FileName
    } finally {
        if (-not $app.HasExited -and (-not $app.CloseMainWindow() -or -not $app.WaitForExit(5000))) {
            Stop-Process -InputObject $app
            $app.WaitForExit()
        }
        $app.Dispose()
    }
}

function Remove-TestInstall {
    $result = Start-Process -FilePath $remove -ArgumentList '/S' -PassThru -Wait -WindowStyle Hidden
    if ($result.ExitCode -ne 0) { throw "Uninstaller exited with code $($result.ExitCode)." }
    Confirm-Condition (-not (Test-Path -LiteralPath $install) -and -not (Test-Path -LiteralPath $registry)) 'Uninstall removed the complete app directory and installed-app entry.'
    Confirm-Condition (-not (Test-Path -LiteralPath $desktop) -and -not (Test-Path -LiteralPath $start)) 'Uninstall removed both shortcuts.'
    Confirm-Data
}

$desktopRuntimes = @(
    Join-Path $env:ProgramW6432 'dotnet\shared\Microsoft.WindowsDesktop.App'
    Join-Path ${env:ProgramFiles(x86)} 'dotnet\shared\Microsoft.WindowsDesktop.App'
)
Confirm-Condition (-not ($desktopRuntimes | Where-Object { Test-Path -LiteralPath $_ })) 'The offline lab has no system-wide modern .NET Desktop runtime.'
Start-Setup $Setup
Confirm-Condition ((Get-FileHash -LiteralPath $exe).Hash -eq $ExpectedAppHash) 'Installed EXE matches the published payload.'
Confirm-Condition ((Get-ItemProperty -LiteralPath $registry).DisplayVersion -eq $Version) 'Windows uninstall entry shows the correct version.'
$shell = New-Object -ComObject WScript.Shell
foreach ($shortcut in $desktop,$start) {
    Confirm-Condition (Test-Path -LiteralPath $shortcut) "Created $([IO.Path]::GetFileName($shortcut)) under $([IO.Path]::GetDirectoryName($shortcut))."
    $fields = $shell.CreateShortcut($shortcut)
    Confirm-Condition ($fields.TargetPath -eq $exe -and ($fields.IconLocation -replace ',\s*0$', ',0') -eq "$exe,0") 'Shortcut launches the installed app and uses its icon.'
}
Confirm-Data
$checklist.Add('Fresh install retained the synthetic local history and document.')
$nativeDependencies = @(Confirm-AppLaunch $workspace)
Remove-TestInstall

Start-Setup $PreviousSetup
Confirm-Condition ((Get-ItemProperty -LiteralPath $registry).DisplayVersion -eq $PreviousVersion) "The previous setup installed the actual $PreviousVersion release."
Start-Setup $Setup
Confirm-Condition ((Get-FileHash -LiteralPath $exe).Hash -eq $ExpectedAppHash -and (Get-ItemProperty -LiteralPath $registry).DisplayVersion -eq $Version) 'The upgrade installed the expected executable and version.'
Confirm-Data
$checklist.Add('Upgrade retained the synthetic local history and document.')
$null = Confirm-AppLaunch ($workspace + '-upgrade')

Remove-TestInstall
$checklist.Add('Uninstall retained the synthetic local history and document.')

[pscustomobject]@{
    windows = Get-CimInstance Win32_OperatingSystem | Select-Object Caption,BuildNumber,OSArchitecture
    setupHash = (Get-FileHash -LiteralPath $Setup).Hash
    appHash = $ExpectedAppHash
    version = $Version
    bundledRuntimeVersion = $ExpectedRuntime
    loadedVisualCppLibraries = $nativeDependencies
    checks = $checklist
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $Report -Encoding UTF8
