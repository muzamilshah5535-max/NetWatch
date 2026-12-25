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

if (-not $main.Contains('DeviceStatusGrid.ItemsSource')) {
    $gridMarker = '            RouterDevicesGrid.ItemsSource = _routerDevices;'
    if (-not $main.Contains($gridMarker)) { throw 'Could not find RouterDevicesGrid initialization.' }
    $main = $main.Replace($gridMarker, $gridMarker + [string][char]10 +
        '            DeviceStatusGrid.ItemsSource = _devicePresence.Items;' + [string][char]10 + '            PresenceSummaryText.Text = _devicePresence.Summary;')
}

if (-not $main.Contains('_devicePresence.Apply(found);')) {
    $applyMarker = '            RouterDevicesGrid.Items.Refresh();'
    if (-not $main.Contains($applyMarker)) { throw 'Could not find ApplyRouterDevices refresh block.' }
    $apply = @'
            // The connected-device endpoint is a complete successful snapshot.
            // Only this success path updates presence; failed requests keep the
            // previous status and last-seen history intact.
            _devicePresence.Apply(found);
            DeviceStatusGrid.Items.Refresh();
            PresenceSummaryText.Text = _devicePresence.Summary;
            RouterDevicesGrid.Items.Refresh();
'@
    $apply = $apply.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($applyMarker, $apply)
}

[IO.File]::WriteAllText($mainPath, $main, (New-Object System.Text.UTF8Encoding($false)))

$xamlPath = Join-Path $source 'MainWindow.xaml'
$xaml = [IO.File]::ReadAllText($xamlPath)
if (-not $xaml.Contains('x:Name="DeviceStatusGrid"')) {
    $tab = @'
            <TabItem Header="Device Status">
                <Grid Margin="18">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="*"/>
                    </Grid.RowDefinitions>
                    <StackPanel Grid.Row="0" Margin="0,0,0,12">
                        <TextBlock Text="Device presence and last-seen history" FontSize="22" FontWeight="SemiBold" Foreground="#172033"/>
                        <TextBlock x:Name="PresenceSummaryText" Text="Connect to your Huawei router and refresh its device list to check presence." TextWrapping="Wrap" Margin="0,6,0,8" Foreground="#475569"/>
                        <Button Content="Refresh presence from router" Click="HuaweiRefreshButton_Click" HorizontalAlignment="Left" Padding="12,6" Margin="0,0,0,8"/>
                        <TextBlock Text="Online means the device appears in the latest successful router connected-device snapshot. Offline means it was previously observed but is absent from that snapshot. Devices are marked Not checked after restarting NetWatch until the next successful refresh. This status is based on the router report, not an ICMP ping." TextWrapping="Wrap" Foreground="#64748B"/>
                    </StackPanel>
                    <DataGrid x:Name="DeviceStatusGrid" Grid.Row="1" AutoGenerateColumns="False" IsReadOnly="True" CanUserAddRows="False" AlternationCount="2">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Device name" Binding="{Binding DeviceName}" Width="*"/>
                            <DataGridTextColumn Header="Status" Binding="{Binding Status}" Width="105"/>
                            <DataGridTextColumn Header="IP address" Binding="{Binding IpAddress}" Width="145"/>
                            <DataGridTextColumn Header="MAC address" Binding="{Binding MacAddress}" Width="170"/>
                            <DataGridTextColumn Header="Connection" Binding="{Binding Connection}" Width="100"/>
                            <DataGridTextColumn Header="Last seen" Binding="{Binding LastSeenText}" Width="155"/>
                        </DataGrid.Columns>
                    </DataGrid>
                </Grid>
            </TabItem>

'@
    $tab = $tab.Replace(([string][char]13 + [string][char]10), [string][char]10)
    $marker = '            <TabItem Header="Domains">'
    if (-not $xaml.Contains($marker)) { throw 'Could not find Domains tab insertion point.' }
    $xaml = $xaml.Replace($marker, $tab + $marker)
}
[IO.File]::WriteAllText($xamlPath, $xaml, (New-Object System.Text.UTF8Encoding($false)))

$assemblyPath = Join-Path $source 'Properties\AssemblyInfo.cs'
$assembly = [IO.File]::ReadAllText($assemblyPath)
$assembly = $assembly.Replace('0.5.11.0', '0.5.12.0')
[IO.File]::WriteAllText($assemblyPath, $assembly, (New-Object System.Text.UTF8Encoding($false)))

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\README-v0.5.12.md') -Destination (Join-Path $env:SOURCE_DIR 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\RELEASE-NOTES-v0.5.12.md') -Destination (Join-Path $env:SOURCE_DIR 'RELEASE-NOTES.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'installer\NetWatch.iss') -Destination (Join-Path $env:SOURCE_DIR 'installer\NetWatch.iss') -Force

Write-Host 'Applied NetWatch v0.5.12 router-backed device presence and local last-seen history.'
