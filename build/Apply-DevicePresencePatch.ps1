$ErrorActionPreference = 'Stop'

$source = Join-Path $env:SOURCE_DIR 'src\NetWatch'
if (-not (Test-Path (Join-Path $source 'NetWatch.csproj'))) {
    throw "NetWatch project not found under SOURCE_DIR: $env:SOURCE_DIR"
}

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\DevicePresenceTracker.cs') -Destination (Join-Path $source 'DevicePresenceTracker.cs') -Force

$projectPath = Join-Path $source 'NetWatch.csproj'
$project = [IO.File]::ReadAllText($projectPath)
if (-not $project.Contains('<Compile Include="DevicePresenceTracker.cs"/>')) {
    $marker = '<Compile Include="HuaweiRouterClient.cs"/>'
    if (-not $project.Contains($marker)) { throw 'Could not find HuaweiRouterClient.cs compile entry.' }
    $project = $project.Replace($marker, $marker + [Environment]::NewLine + '    <Compile Include="DevicePresenceTracker.cs"/>')
}
[IO.File]::WriteAllText($projectPath, $project, (New-Object System.Text.UTF8Encoding($false)))

$mainPath = Join-Path $source 'MainWindow.xaml.cs'
$main = [IO.File]::ReadAllText($mainPath).Replace(([string][char]13 + [string][char]10), [string][char]10)

if (-not $main.Contains('_devicePresence')) {
    $fieldMarker = '        private bool _routerSyncInProgress;'
    if (-not $main.Contains($fieldMarker)) { throw 'Could not find the Huawei router synchronization field.' }
    $main = $main.Replace($fieldMarker, $fieldMarker + [string][char]10 +
        '        private readonly DevicePresenceTracker _devicePresence = new DevicePresenceTracker();')
}

$gridBinding = '            RouterDevicesGrid.ItemsSource = _routerDevices;'
if ($main.Contains($gridBinding)) {
    $main = $main.Replace($gridBinding, '            RouterDevicesGrid.ItemsSource = _devicePresence.Items;')
}
if (-not $main.Contains('RouterDevicesGrid.ItemsSource = _devicePresence.Items;')) {
    throw 'Could not bind the Huawei Router table to the device-presence inventory.'
}

$summaryInit = '            PresenceSummaryText.Text = _devicePresence.Summary;'
$bindingLine = '            RouterDevicesGrid.ItemsSource = _devicePresence.Items;'
if (-not $main.Contains($summaryInit + [string][char]10 + $bindingLine)) {
    if (-not $main.Contains($bindingLine)) { throw 'Could not locate Huawei Router table binding for summary initialization.' }
    $main = $main.Replace($bindingLine, $bindingLine + [string][char]10 + $summaryInit)
}

if (-not $main.Contains('_devicePresence.Apply(found);')) {
    $applyMarker = '            RouterDevicesGrid.Items.Refresh();'
    if (-not $main.Contains($applyMarker)) { throw 'Could not find ApplyRouterDevices grid refresh.' }
    $apply = @'
            // Status is taken from the router's explicit per-device DevStatus.
            // A missing row is "Not listed", never guessed to be Offline.
            _devicePresence.Apply(found);
            PresenceSummaryText.Text = _devicePresence.Summary;
            RouterDevicesGrid.Items.Refresh();
'@
    $apply = $apply.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($applyMarker, $apply)
}

[IO.File]::WriteAllText($mainPath, $main, (New-Object System.Text.UTF8Encoding($false)))

$xamlPath = Join-Path $source 'MainWindow.xaml'
$xaml = [IO.File]::ReadAllText($xamlPath)

$routerStatus = '                        <TextBlock x:Name="RouterStatusText" Text="Not connected. The router list is read only until you connect." TextWrapping="Wrap" Foreground="#475569" Margin="0,0,0,6"/>'
if (-not $xaml.Contains('x:Name="PresenceSummaryText"')) {
    if (-not $xaml.Contains($routerStatus)) { throw 'Could not locate RouterStatusText in Huawei Router tab.' }
    $xaml = $xaml.Replace($routerStatus, $routerStatus + [string][char]10 +
        '                        <TextBlock x:Name="PresenceSummaryText" Text="Device status is read from the router DevStatus field. Connection type and duration are read from the router; per-device rates are shown when firmware provides them." TextWrapping="Wrap" Foreground="#64748B" Margin="0,0,0,8"/>')
}

$xaml = $xaml.Replace('Header="Device name" Binding="{Binding Host}"', 'Header="Device name" Binding="{Binding DeviceName}"')
$xaml = $xaml.Replace('Header="Connection" Binding="{Binding Port}"', 'Header="Port ID" Binding="{Binding Connection}"')

if (-not $xaml.Contains('Header="Connection type"')) {
    $portIdColumn = '<DataGridTextColumn Header="Port ID" Binding="{Binding Connection}" Width="110"/>'
    if (-not $xaml.Contains($portIdColumn)) { throw 'Could not locate Huawei Port ID column.' }
    $xaml = $xaml.Replace($portIdColumn, $portIdColumn + [string][char]10 +
        '                            <DataGridTextColumn Header="Connection type" Binding="{Binding PortType}" Width="115"/>')
}

if (-not $xaml.Contains('Header="Device status"')) {
    $deviceNameColumn = '<DataGridTextColumn Header="Device name" Binding="{Binding DeviceName}" Width="*"/>'
    if (-not $xaml.Contains($deviceNameColumn)) { throw 'Could not locate Huawei device-name column.' }
    $statusColumns = $deviceNameColumn + [string][char]10 +
        '                            <DataGridTextColumn Header="Device status" Binding="{Binding Status}" Width="105"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Connection duration" Binding="{Binding ConnectionDuration}" Width="145"/>' + [string][char]10
    $xaml = $xaml.Replace($deviceNameColumn, $statusColumns)
}

if (-not $xaml.Contains('Header="Last seen"')) {
    $typeColumn = '<DataGridTextColumn Header="Type" Binding="{Binding DeviceType}" Width="120"/>'
    if (-not $xaml.Contains($typeColumn)) { throw 'Could not locate Huawei device type column.' }
    $replacementColumns = '<DataGridTextColumn Header="Device type" Binding="{Binding DeviceTypeDisplay}" Width="120"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Download" Binding="{Binding DownloadRateText}" Width="110"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Upload" Binding="{Binding UploadRateText}" Width="110"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Last seen" Binding="{Binding LastSeenText}" Width="155"/>'
    $xaml = $xaml.Replace($typeColumn, $replacementColumns)
}

[IO.File]::WriteAllText($xamlPath, $xaml, (New-Object System.Text.UTF8Encoding($false)))

$assemblyPath = Join-Path $source 'Properties\AssemblyInfo.cs'
$assembly = [IO.File]::ReadAllText($assemblyPath)
$assembly = $assembly.Replace('0.5.12.0', '0.5.14.0')
[IO.File]::WriteAllText($assemblyPath, $assembly, (New-Object System.Text.UTF8Encoding($false)))

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\README-v0.5.14.md') -Destination (Join-Path $env:SOURCE_DIR 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\RELEASE-NOTES-v0.5.14.md') -Destination (Join-Path $env:SOURCE_DIR 'RELEASE-NOTES.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'installer\NetWatch.iss') -Destination (Join-Path $env:SOURCE_DIR 'installer\NetWatch.iss') -Force

Write-Host 'Applied NetWatch v0.5.14 router-reported status in the Huawei Router table.'
