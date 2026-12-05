param(
    [Parameter(Mandatory)] [ValidateSet('Shortcuts', 'Msi')] [string] $Kind,
    [Parameter(Mandatory)] [string] $Path
)

$ErrorActionPreference = 'Stop'

if ($Kind -eq 'Shortcuts') {
    $shell = New-Object -ComObject WScript.Shell
    $shortcuts = @(Get-ChildItem -LiteralPath $Path -Filter '*.lnk' -File | ForEach-Object {
        $shortcut = $shell.CreateShortcut($_.FullName)
        [ordered] @{
            file = $_.Name
            target = $shortcut.TargetPath
            arguments = $shortcut.Arguments
            workingDirectory = $shortcut.WorkingDirectory
            description = $shortcut.Description
        }
    })
    ConvertTo-Json -InputObject $shortcuts -Depth 4 -Compress
    return
}

function Invoke-Dispatch($Object, [string] $Name, [string] $Kind, [object[]] $Arguments) {
    $Object.GetType().InvokeMember($Name, $Kind, $null, $Object, $Arguments)
}

$installer = New-Object -ComObject WindowsInstaller.Installer
$database = Invoke-Dispatch $installer 'OpenDatabase' 'InvokeMethod' @($Path, 0)
$queries = [ordered] @{
    properties = [ordered] @{ table = 'Property'; fields = @('Property', 'Value') }
    directories = [ordered] @{ table = 'Directory'; fields = @('Directory', 'Directory_Parent', 'DefaultDir') }
    files = [ordered] @{ table = 'File'; fields = @('FileName', 'FileSize', 'Version') }
    registry = [ordered] @{ table = 'Registry'; fields = @('Root', 'Key', 'Name') }
    shortcuts = [ordered] @{ table = 'Shortcut'; fields = @('Name', 'Target', 'Arguments') }
    customActions = [ordered] @{ table = 'CustomAction'; fields = @('Action', 'Type', 'Source', 'Target') }
    executeSequence = [ordered] @{ table = 'InstallExecuteSequence'; fields = @('Action', 'Condition', 'Sequence') }
    launchConditions = [ordered] @{ table = 'LaunchCondition'; fields = @('Condition', 'Description') }
    media = [ordered] @{ table = 'Media'; fields = @('DiskId', 'LastSequence', 'Cabinet') }
    upgrade = [ordered] @{ table = 'Upgrade'; fields = @('UpgradeCode', 'VersionMin', 'VersionMax', 'ActionProperty') }
}
$result = [ordered] @{}

foreach ($name in $queries.Keys) {
    $table = $queries[$name].table
    $fields = $queries[$name].fields
    $quotedFields = $fields | ForEach-Object { '`' + $_ + '`' }
    $sql = 'SELECT ' + ($quotedFields -join ', ') + ' FROM `' + $table + '`'
    $rows = [System.Collections.Generic.List[object]]::new()
    try {
        $view = Invoke-Dispatch $database 'OpenView' 'InvokeMethod' @($sql)
        $null = Invoke-Dispatch $view 'Execute' 'InvokeMethod' @()
        while ($record = Invoke-Dispatch $view 'Fetch' 'InvokeMethod' @()) {
            $row = [ordered] @{}
            for ($i = 0; $i -lt $fields.Count; $i++) {
                $row[$fields[$i]] = Invoke-Dispatch $record 'StringData' 'GetProperty' @(1 + $i)
            }
            if ($name -ne 'properties' -or $row.Property -in @('ProductName', 'ProductCode', 'ProductVersion', 'UpgradeCode', 'Manufacturer', 'ALLUSERS')) {
                $rows.Add($row)
            }
        }
        $result[$name] = @{ rows = $rows.ToArray() }
        $null = Invoke-Dispatch $view 'Close' 'InvokeMethod' @()
    } catch {
        $result[$name] = @{ error = $_.Exception.Message }
    }
}

ConvertTo-Json -InputObject $result -Depth 8 -Compress
