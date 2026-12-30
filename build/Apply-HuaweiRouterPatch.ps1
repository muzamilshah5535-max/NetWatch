$ErrorActionPreference = 'Stop'

$source = Join-Path $env:SOURCE_DIR 'src\NetWatch'
if (-not (Test-Path (Join-Path $source 'NetWatch.csproj'))) {
    throw "NetWatch project not found under SOURCE_DIR: $env:SOURCE_DIR"
}

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\HuaweiRouterClient.cs') -Destination (Join-Path $source 'HuaweiRouterClient.cs') -Force

# Register the new source file in the original .NET Framework 4.8 WPF project.
$projectPath = Join-Path $source 'NetWatch.csproj'
$project = [IO.File]::ReadAllText($projectPath)
if (-not $project.Contains('<Compile Include="HuaweiRouterClient.cs"/>')) {
    $compileMarker = '<Compile Include="DeviceNameResolver.cs"/>'
    if (-not $project.Contains($compileMarker)) { throw 'DeviceNameResolver compile entry was not found in NetWatch.csproj.' }
    $project = $project.Replace($compileMarker, $compileMarker + [Environment]::NewLine + '    <Compile Include="HuaweiRouterClient.cs"/>')
}
[IO.File]::WriteAllText($projectPath, $project, (New-Object System.Text.UTF8Encoding($false)))

# Patch code-behind: router calls run on a worker thread; passwords are never saved to disk.
$mainPath = Join-Path $source 'MainWindow.xaml.cs'
$main = [IO.File]::ReadAllText($mainPath).Replace(([string][char]13 + [string][char]10), [string][char]10)
$fieldMarker = '        private readonly DomainEventStore _store = new DomainEventStore();'
if (-not $main.Contains('_routerDevices')) {
    if (-not $main.Contains($fieldMarker)) { throw 'Could not find the DomainEventStore field in MainWindow.xaml.cs.' }
    $fieldAdd = @'
        private readonly ObservableCollection<HuaweiRouterDevice> _routerDevices = new ObservableCollection<HuaweiRouterDevice>();
        private readonly Dictionary<string, HuaweiRouterDevice> _routerDeviceCache = new Dictionary<string, HuaweiRouterDevice>(StringComparer.OrdinalIgnoreCase);
        private HuaweiRouterClient _huaweiRouter;
        private bool _routerSyncInProgress;
'@
    $fieldAdd = $fieldAdd.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($fieldMarker, $fieldMarker + [string][char]10 + $fieldAdd)
}

$gridMarker = '            DevicesGrid.ItemsSource = _devices;'
if (-not $main.Contains('RouterDevicesGrid.ItemsSource')) {
    if (-not $main.Contains($gridMarker)) { throw 'Could not find DevicesGrid initialization.' }
    $main = $main.Replace($gridMarker, $gridMarker + [string][char]10 + '            RouterDevicesGrid.ItemsSource = _routerDevices;' + [string][char]10 + '            RouterHostBox.Text = GetDefaultGatewayIPv4();')
}

# Do not let a late reverse-DNS result overwrite the router-reported label.
$resolveMarker = '                            current.DeviceName = task.Result;'
if ($main.Contains($resolveMarker)) {
    $resolveReplacement = @'
                            if (String.IsNullOrWhiteSpace(current.DeviceName) ||
                                String.Equals(current.DeviceName, "Unknown", StringComparison.OrdinalIgnoreCase))
                                current.DeviceName = task.Result;
'@
    $resolveReplacement = $resolveReplacement.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($resolveMarker, $resolveReplacement)
}

$insertMarker = '        private void RefreshDevices()'
if (-not $main.Contains('private async void ConnectHuaweiRouterButton_Click')) {
    if (-not $main.Contains($insertMarker)) { throw 'Could not find RefreshDevices() insertion point.' }
    $methods = @'
        private void CopyRouterDiagnosticsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string details = "NetWatch 0.5.15 router sync diagnostics" + Environment.NewLine +
                    "Router address: " + (RouterHostBox == null ? String.Empty : RouterHostBox.Text.Trim()) + Environment.NewLine +
                    "Transport: " + (HuaweiUseHttpsCheckBox != null && HuaweiUseHttpsCheckBox.IsChecked == true ? "HTTPS" : "HTTP") + Environment.NewLine +
                    "Result: " + (RouterStatusText == null ? "No status available." : RouterStatusText.Text);
                System.Windows.Clipboard.SetText(details);
                if (RouterCopyStatusText != null)
                    RouterCopyStatusText.Text = "Diagnostics copied. Paste the text into your support message; it contains no password or session cookie.";
            }
            catch (Exception ex)
            {
                if (RouterCopyStatusText != null)
                    RouterCopyStatusText.Text = "Could not copy diagnostics: " + ex.Message;
            }
        }

        private static string GetDefaultGatewayIPv4()
        {
            try
            {
                var adapters = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                 n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211))
                    .OrderBy(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 0 : 1);
                foreach (var adapter in adapters)
                {
                    foreach (var gateway in adapter.GetIPProperties().GatewayAddresses)
                    {
                        if (gateway.Address != null && HuaweiRouterClient.IsPrivateIPv4(gateway.Address))
                            return gateway.Address.ToString();
                    }
                }
            }
            catch { }
            return String.Empty;
        }

        private async void ConnectHuaweiRouterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_routerSyncInProgress) return;
            HuaweiRouterClient candidate = null;
            _routerSyncInProgress = true;
            HuaweiConnectButton.IsEnabled = false;
            HuaweiRefreshButton.IsEnabled = false;
            RouterStatusText.Text = "Connecting to the router and reading its device list...";
            try
            {
                candidate = new HuaweiRouterClient(
                    RouterHostBox.Text.Trim(), RouterUsernameBox.Text.Trim(),
                    RouterPasswordBox.Password, HuaweiUseHttpsCheckBox.IsChecked == true);
                HuaweiRouterClient connectingClient = candidate;
                IList<HuaweiRouterDevice> found = await Task.Run(() => connectingClient.GetDevices());

                if (_huaweiRouter != null) _huaweiRouter.Dispose();
                _huaweiRouter = candidate;
                previousRates.Clear();
                candidate = null;
                ApplyRouterDevices(found);
                RouterPasswordBox.Clear();
                HuaweiRefreshButton.IsEnabled = true;
                RouterStatusText.Text = "Connected to " + RouterHostBox.Text.Trim() + ". Router returned " +
                    found.Count + " device(s). Last synchronized: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ".";
            }
            catch (Exception ex)
            {
                if (candidate != null) candidate.Dispose();
                RouterStatusText.Text = "Router sync failed: " + ex.Message;
                HuaweiRefreshButton.IsEnabled = _huaweiRouter != null;
            }
            finally
            {
                _routerSyncInProgress = false;
                HuaweiConnectButton.IsEnabled = true;
            }
        }

        private async void HuaweiRefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (_huaweiRouter == null || _routerSyncInProgress) return;
            _routerSyncInProgress = true;
            HuaweiRefreshButton.IsEnabled = false;
            HuaweiConnectButton.IsEnabled = false;
            RouterStatusText.Text = "Refreshing the router's connected-device list...";
            try
            {
                HuaweiRouterClient activeClient = _huaweiRouter;
                IList<HuaweiRouterDevice> found = await Task.Run(() => activeClient.GetDevices());
                ApplyRouterDevices(found);
                RouterStatusText.Text = "Router returned " + found.Count + " device(s). Last synchronized: " +
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ".";
            }
            catch (Exception ex)
            {
                previousRates.Clear();
                RouterStatusText.Text = "Router refresh failed: " + ex.Message;
                routerRefreshFailed = true;
                RefreshOperations();
            }
            finally
            {
                _routerSyncInProgress = false;
                HuaweiRefreshButton.IsEnabled = _huaweiRouter != null;
                HuaweiConnectButton.IsEnabled = true;
            }
        }

        private void ApplyRouterDevices(IList<HuaweiRouterDevice> found)
        {
            _routerDevices.Clear();
            _routerDeviceCache.Clear();
            foreach (HuaweiRouterDevice routerDevice in found.OrderBy(d => d.IpAddress, StringComparer.Ordinal))
            {
                _routerDevices.Add(routerDevice);
                _routerDeviceCache[routerDevice.IpAddress] = routerDevice;
                DeviceRecord current = _devices.FirstOrDefault(d =>
                    String.Equals(d.IpAddress, routerDevice.IpAddress, StringComparison.OrdinalIgnoreCase));
                if (current == null)
                {
                    current = new DeviceRecord
                    {
                        IpAddress = routerDevice.IpAddress,
                        MacAddress = routerDevice.MacAddress,
                        DeviceName = routerDevice.Host,
                        LastSeen = DateTime.MinValue
                    };
                    _devices.Add(current);
                }
                else
                {
                    if (!String.IsNullOrWhiteSpace(routerDevice.MacAddress))
                        current.MacAddress = routerDevice.MacAddress;
                    if (!String.IsNullOrWhiteSpace(routerDevice.Host) &&
                        !String.Equals(routerDevice.Host, "Unknown", StringComparison.OrdinalIgnoreCase))
                        current.DeviceName = routerDevice.Host;
                }
            }
            RouterDevicesGrid.Items.Refresh();
            DevicesGrid.Items.Refresh();
            UpdateCounts();
        }

'@
    $methods = $methods.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd() + [string][char]10 + [string][char]10
    $main = $main.Replace($insertMarker, $methods + $insertMarker)
}

$mergeMarker = @'
            _devices.Clear();
            foreach (var d in known.Values.OrderBy(x => x.IpAddress))
'@
$mergeMarker = $mergeMarker.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
if (-not $main.Contains('_routerDeviceCache.Values')) {
    if (-not $main.Contains($mergeMarker)) { throw 'Could not locate the device collection rebuild block.' }
    $merge = @'
            foreach (var routerDevice in _routerDeviceCache.Values)
            {
                DeviceRecord existing;
                if (!known.TryGetValue(routerDevice.IpAddress, out existing))
                    existing = new DeviceRecord { IpAddress = routerDevice.IpAddress, MacAddress = routerDevice.MacAddress, DeviceName = routerDevice.Host };
                else
                {
                    if (!String.IsNullOrWhiteSpace(routerDevice.MacAddress)) existing.MacAddress = routerDevice.MacAddress;
                    if (!String.IsNullOrWhiteSpace(routerDevice.Host) &&
                        !String.Equals(routerDevice.Host, "Unknown", StringComparison.OrdinalIgnoreCase))
                        existing.DeviceName = routerDevice.Host;
                }
                known[routerDevice.IpAddress] = existing;
            }

            _devices.Clear();
            foreach (var d in known.Values.OrderBy(x => x.IpAddress))
'@
    $merge = $merge.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($mergeMarker, $merge)
}

$countMarker = '            DeviceCount.Text = _devices.Count.ToString();'
if (-not $main.Contains('RouterDeviceCount.Text')) {
    if (-not $main.Contains($countMarker)) { throw 'Could not locate UpdateCounts() device count.' }
    $main = $main.Replace($countMarker, $countMarker + [string][char]10 + '            RouterDeviceCount.Text = _routerDeviceCache.Count.ToString();')
}

# Only window shutdown owns router disposal. DNS Stop is independent.
$closeMarker = '            base.OnClosed(e);'
if (-not $main.Contains($closeMarker)) { throw 'Missing window shutdown marker.' }
$main = $main.Replace($closeMarker, '            if (_huaweiRouter != null) { _huaweiRouter.Dispose(); _huaweiRouter = null; }' + [string][char]10 + $closeMarker)
[IO.File]::WriteAllText($mainPath, $main, (New-Object System.Text.UTF8Encoding($false)))

# Filter subnet broadcast / multicast / all-ones MAC entries in the ARP scan.
$arpPath = Join-Path $source 'ArpScanner.cs'
$arp = [IO.File]::ReadAllText($arpPath).Replace(([string][char]13 + [string][char]10), [string][char]10)
$oldFilter = '                        if (ip.StartsWith("224.") || ip == "255.255.255.255") continue;'
$newFilter = '                        if (IsBroadcastOrNonUnicast(address, localAddress, mask, match.Groups[2].Value)) continue;'
if ($arp.Contains($oldFilter)) { $arp = $arp.Replace($oldFilter, $newFilter) }
if (-not $arp.Contains('internal static bool IsBroadcastOrNonUnicast')) {
    $arpMarker = '        private static IPAddress FindIPv4Mask(IPAddress localAddress)'
    if (-not $arp.Contains($arpMarker)) { throw 'Could not find ArpScanner helper insertion point.' }
    $helper = @'
        internal static bool IsBroadcastOrNonUnicast(IPAddress candidate, IPAddress localAddress, IPAddress mask, string mac)
        {
            if (candidate == null || localAddress == null || mask == null) return true;
            byte[] address = candidate.GetAddressBytes();
            byte[] local = localAddress.GetAddressBytes();
            byte[] maskBytes = mask.GetAddressBytes();
            if (address.Length != 4 || local.Length != 4 || maskBytes.Length != 4) return true;
            if (address[0] == 0 || address[0] >= 224) return true;
            if (candidate.Equals(localAddress) || candidate.Equals(IPAddress.Broadcast)) return true;
            string normalizedMac = (mac ?? String.Empty).Replace(":", "").Replace("-", "").ToLowerInvariant();
            if (normalizedMac == "ffffffffffff") return true;

            int prefixBits = 0;
            for (int i = 0; i < maskBytes.Length; i++)
            {
                byte value = maskBytes[i];
                for (int bit = 7; bit >= 0; bit--)
                {
                    if ((value & (1 << bit)) != 0) prefixBits++;
                    else break;
                }
            }
            if (prefixBits <= 30)
            {
                byte[] network = new byte[4];
                byte[] broadcast = new byte[4];
                for (int i = 0; i < 4; i++)
                {
                    network[i] = (byte)(local[i] & maskBytes[i]);
                    broadcast[i] = (byte)(network[i] | (byte)~maskBytes[i]);
                }
                if (candidate.Equals(new IPAddress(network)) || candidate.Equals(new IPAddress(broadcast)))
                    return true;
            }
            return false;
        }

'@
    $helper = $helper.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd() + [string][char]10 + [string][char]10
    $arp = $arp.Replace($arpMarker, $helper + $arpMarker)
}
[IO.File]::WriteAllText($arpPath, $arp, (New-Object System.Text.UTF8Encoding($false)))

# Add the router panel and device count to the WPF UI.
$xamlPath = Join-Path $source 'MainWindow.xaml'
$xaml = [IO.File]::ReadAllText($xamlPath)
$xaml = $xaml.Replace('<UniformGrid Columns="3" Rows="1" Margin="0,0,0,18">', '<UniformGrid Columns="4" Rows="1" Margin="0,0,0,18">')
if (-not $xaml.Contains('x:Name="RouterDeviceCount"')) {
    $deviceCard = @'
                            <Border Background="White" CornerRadius="8" Padding="18" Margin="5,0">
                                <StackPanel>
                                    <TextBlock Text="Router devices" Foreground="#64748B"/>
                                    <TextBlock x:Name="RouterDeviceCount" Text="0" FontSize="30" FontWeight="Bold" Foreground="#172033"/>
                                </StackPanel>
                            </Border>
'@
    $xaml = $xaml.Replace('<Border Background="White" CornerRadius="8" Padding="18" Margin="10,0,0,0">', $deviceCard + '                            <Border Background="White" CornerRadius="8" Padding="18" Margin="10,0,0,0">')
}

if (-not $xaml.Contains('<TabItem Header="Huawei Router">')) {
    $tab = @'
            <TabItem Header="Huawei Router">
                <Grid Margin="18">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="*"/>
                    </Grid.RowDefinitions>
                    <StackPanel>
                        <TextBlock Text="Read connected devices from your Huawei router" FontSize="22" FontWeight="SemiBold" Foreground="#172033"/>
                        <TextBlock Text="This read-only connection imports the names, IP addresses, MAC addresses and connection details already shown by a compatible router. NetWatch does not change Wi-Fi, DHCP, DNS, firewall or access-control settings." TextWrapping="Wrap" Margin="0,6,0,10" Foreground="#64748B"/>
                        <WrapPanel VerticalAlignment="Center" Margin="0,4,0,8">
                            <StackPanel Margin="0,0,12,8">
                                <TextBlock Text="Router IP address" Foreground="#536174" Margin="0,0,0,4"/>
                                <TextBox x:Name="RouterHostBox" Width="170" Height="30" VerticalContentAlignment="Center" Padding="6,2"/>
                            </StackPanel>
                            <StackPanel Margin="0,0,12,8">
                                <TextBlock Text="Username" Foreground="#536174" Margin="0,0,0,4"/>
                                <TextBox x:Name="RouterUsernameBox" Text="telecomadmin" Width="130" Height="30" VerticalContentAlignment="Center" Padding="6,2"/>
                            </StackPanel>
                            <StackPanel Margin="0,0,12,8">
                                <TextBlock Text="Router password" Foreground="#536174" Margin="0,0,0,4"/>
                                <PasswordBox x:Name="RouterPasswordBox" Width="160" Height="30" Padding="6,2"/>
                            </StackPanel>
                            <CheckBox x:Name="HuaweiUseHttpsCheckBox" Content="Use HTTPS" VerticalAlignment="Bottom" Margin="0,0,14,14"/>
                            <Button x:Name="HuaweiConnectButton" Content="Connect &amp; sync" Click="ConnectHuaweiRouterButton_Click" Background="#2563EB" Foreground="White" Padding="14,7" Margin="0,0,8,8" VerticalAlignment="Bottom"/>
                            <Button x:Name="HuaweiRefreshButton" Content="Refresh router list" Click="HuaweiRefreshButton_Click" IsEnabled="False" Padding="12,7" Margin="0,0,0,8" VerticalAlignment="Bottom"/>
                        </WrapPanel>
                        <TextBlock x:Name="RouterStatusText" Text="Not connected. The router list is read only until you connect." TextWrapping="Wrap" Foreground="#475569" Margin="0,0,0,6"/>
                        <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
                            <Button x:Name="RouterCopyDiagnosticsButton" Content="Copy error details" Click="CopyRouterDiagnosticsButton_Click" Padding="10,5" Margin="0,0,10,0"/>
                            <TextBlock x:Name="RouterCopyStatusText" Text="" VerticalAlignment="Center" Foreground="#64748B" TextWrapping="Wrap"/>
                        </StackPanel>
                        <Border Background="#FFF7ED" BorderBrush="#FDBA74" BorderThickness="1" CornerRadius="6" Padding="10" Margin="0,0,0,10">
                            <TextBlock Text="Security: router credentials are kept in memory only and are not saved to disk or sent to NetWatch servers. Many HG8145V5 firmware versions use HTTP with Base64-obscured passwords, which is not encryption. Use this only on your trusted home LAN. HTTPS is used only when selected and the certificate validates normally; NetWatch does not bypass certificate checks." TextWrapping="Wrap" Foreground="#9A3412"/>
                        </Border>
                    </StackPanel>
                    <DataGrid x:Name="RouterDevicesGrid" Grid.Row="1" AutoGenerateColumns="False">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Device name" Binding="{Binding Host}" Width="*"/>
                            <DataGridTextColumn Header="IP address" Binding="{Binding IpAddress}" Width="150"/>
                            <DataGridTextColumn Header="MAC address" Binding="{Binding MacAddress}" Width="180"/>
                            <DataGridTextColumn Header="Connection" Binding="{Binding Port}" Width="110"/>
                            <DataGridTextColumn Header="Type" Binding="{Binding DeviceType}" Width="120"/>
                        </DataGrid.Columns>
                    </DataGrid>
                </Grid>
            </TabItem>

'@
    $tab = $tab.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd() + [string][char]10
    $xaml = $xaml.Replace('            <TabItem Header="Domains">', $tab + '            <TabItem Header="Domains">')
}

$xaml = $xaml.Replace('NetWatch v0.5.1 includes a local DNS forwarding listener', 'NetWatch v0.5.15 includes a local DNS forwarding listener and an optional read-only Huawei router connection')
$xaml = $xaml.Replace('NetWatch v0.5.4 includes best-effort device-name lookup using DNS PTR records and Windows NetBIOS, plus a local DNS forwarding listener', 'NetWatch v0.5.15 includes read-only Huawei router device discovery plus best-effort DNS PTR and Windows NetBIOS name lookup')
$xaml = $xaml.Replace('NetWatch v0.5.4 • DNS collection is opt-in', 'NetWatch v0.5.15 • router discovery is read-only; DNS collection is opt-in')
[IO.File]::WriteAllText($xamlPath, $xaml, (New-Object System.Text.UTF8Encoding($false)))

$assemblyPath = Join-Path $source 'Properties\AssemblyInfo.cs'
$assembly = [IO.File]::ReadAllText($assemblyPath)
$assembly = $assembly.Replace('0.5.2.0', '0.5.15.0')
[IO.File]::WriteAllText($assemblyPath, $assembly, (New-Object System.Text.UTF8Encoding($false)))

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\README-v0.5.15.md') -Destination (Join-Path $env:SOURCE_DIR 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\RELEASE-NOTES-v0.5.15.md') -Destination (Join-Path $env:SOURCE_DIR 'RELEASE-NOTES.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'installer\NetWatch.iss') -Destination (Join-Path $env:SOURCE_DIR 'installer\NetWatch.iss') -Force

Write-Host 'Applied NetWatch v0.5.15 read-only Huawei router integration and network discovery cleanup.'
