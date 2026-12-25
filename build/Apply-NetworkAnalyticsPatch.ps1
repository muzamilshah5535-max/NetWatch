$ErrorActionPreference = 'Stop'

$source = Join-Path $env:SOURCE_DIR 'src\NetWatch'
if (-not (Test-Path (Join-Path $source 'NetWatch.csproj'))) {
    throw "NetWatch project not found under SOURCE_DIR: $env:SOURCE_DIR"
}

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\NetworkAnalytics.cs') -Destination (Join-Path $source 'NetworkAnalytics.cs') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\DomainEventStore.cs') -Destination (Join-Path $source 'DomainEventStore.cs') -Force

$domainEventPath = Join-Path $source 'DomainEvent.cs'
$domainEvent = [IO.File]::ReadAllText($domainEventPath)
$deviceIpProperty = '        public string DeviceIp { get; set; }'
if (-not $domainEvent.Contains('public string DeviceMac { get; set; }')) {
    if (-not $domainEvent.Contains($deviceIpProperty)) { throw 'Could not find DeviceIp property in DomainEvent.cs.' }
    $domainEvent = $domainEvent.Replace($deviceIpProperty, $deviceIpProperty + [string][char]10 +
        '        public string DeviceMac { get; set; }' + [string][char]10 +
        '        public string DeviceName { get; set; }')
    [IO.File]::WriteAllText($domainEventPath, $domainEvent, (New-Object System.Text.UTF8Encoding($false)))
}

$projectPath = Join-Path $source 'NetWatch.csproj'
$project = [IO.File]::ReadAllText($projectPath)
if (-not $project.Contains('<Compile Include="NetworkAnalytics.cs"/>')) {
    $marker = '<Compile Include="DomainEventStore.cs"/>'
    if (-not $project.Contains($marker)) { throw 'Could not find DomainEventStore.cs compile entry.' }
    $project = $project.Replace($marker, $marker + [Environment]::NewLine + '    <Compile Include="NetworkAnalytics.cs"/>')
}
[IO.File]::WriteAllText($projectPath, $project, (New-Object System.Text.UTF8Encoding($false)))

$mainPath = Join-Path $source 'MainWindow.xaml.cs'
$main = [IO.File]::ReadAllText($mainPath).Replace(([string][char]13 + [string][char]10), [string][char]10)

if (-not $main.Contains('using System.Windows.Controls;')) {
    $usingMarker = 'using System.Windows;'
    if (-not $main.Contains($usingMarker)) { throw 'Could not find WPF using statements in MainWindow.xaml.cs.' }
    $main = $main.Replace($usingMarker, $usingMarker + [string][char]10 + 'using System.Windows.Controls;')
}

$fieldMarker = '        private readonly DevicePresenceTracker _devicePresence = new DevicePresenceTracker();'
if (-not $main.Contains('_trafficHistory')) {
    if (-not $main.Contains($fieldMarker)) { throw 'DevicePresenceTracker field was not found; analytics patch must run after device presence patch.' }
    $fields = @'
        private readonly ObservableCollection<DomainSummaryRecord> _domainSummary = new ObservableCollection<DomainSummaryRecord>();
        private readonly ObservableCollection<DomainEvent> _filteredDomainEvents = new ObservableCollection<DomainEvent>();
        private readonly ObservableCollection<DeviceTrafficSample> _trafficSamples = new ObservableCollection<DeviceTrafficSample>();
        private readonly TrafficHistoryStore _trafficHistory = new TrafficHistoryStore();
        private DispatcherTimer _routerAutoRefreshTimer;
        private bool _updatingDomainFilters;
        private volatile Dictionary<string, DomainDeviceIdentity> _domainDeviceIdentityByIp =
            new Dictionary<string, DomainDeviceIdentity>(StringComparer.OrdinalIgnoreCase);
'@
    $fields = $fields.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($fieldMarker, $fieldMarker + [string][char]10 + $fields)
}

$eventAppendMarker = '            try { _store.Append(item); }'
if (-not $main.Contains('item.DeviceMac = identity.MacAddress;')) {
    if (-not $main.Contains($eventAppendMarker)) { throw 'Could not find DNS event persistence line.' }
    $identityCode = @'
            if (item != null)
            {
                Dictionary<string, DomainDeviceIdentity> identitySnapshot = _domainDeviceIdentityByIp;
                DomainDeviceIdentity identity;
                if (identitySnapshot.TryGetValue((item.DeviceIp ?? String.Empty).Trim(), out identity))
                {
                    item.DeviceMac = identity.MacAddress ?? String.Empty;
                    item.DeviceName = String.IsNullOrWhiteSpace(identity.DeviceName)
                        ? "Unknown device" : identity.DeviceName;
                }
                else
                {
                    item.DeviceMac = String.Empty;
                    item.DeviceName = "Unknown device";
                }
            }
'@
    $identityCode = $identityCode.Replace(([string][char]13 + [string][char]10), [string][char]10)
    $main = $main.Replace($eventAppendMarker, $identityCode + $eventAppendMarker)
}

# Bind the new collections after InitializeComponent has created the controls.
$domainBinding = '            DomainsGrid.ItemsSource = _events;'
if ($main.Contains($domainBinding)) {
    $main = $main.Replace($domainBinding, '            DomainsGrid.ItemsSource = _filteredDomainEvents;' + [string][char]10 +
        '            DomainSummaryGrid.ItemsSource = _domainSummary;' + [string][char]10 +
        '            TrafficHistoryGrid.ItemsSource = _trafficSamples;')
}
if (-not $main.Contains('DomainSummaryGrid.ItemsSource = _domainSummary;')) {
    throw 'Could not bind the new domain summary grid.'
}

# Initialize the router refresh timer and load saved traffic samples.
$main = $main.Replace('_store.LoadRecent(500)', '_store.LoadRecent(5000)')
$main = $main.Replace('while (_events.Count > 1000)', 'while (_events.Count > 5000)')

$recentBinding = '            RecentGrid.ItemsSource = _events;'
if (-not $main.Contains('_routerAutoRefreshTimer = new DispatcherTimer();')) {
    if (-not $main.Contains($recentBinding)) { throw 'Could not find recent DNS grid initialization.' }
    $initialize = @'
            DomainDeviceFilter.Items.Clear();
            DomainDeviceFilter.Items.Add("All devices");
            DomainDeviceFilter.SelectedIndex = 0;
            DomainTimeFilter.SelectedIndex = 4;
            _routerAutoRefreshTimer = new DispatcherTimer();
            _routerAutoRefreshTimer.Tick += RouterAutoRefreshTimer_Tick;
            foreach (DeviceTrafficSample sample in _trafficHistory.LoadRecent(500))
                _trafficSamples.Add(sample);
            TrafficSummaryText.Text = _trafficSamples.Count == 0
                ? "No per-device traffic samples have been received yet. Connect to the router and refresh; rates appear only when its firmware supplies them."
                : "Loaded " + _trafficSamples.Count + " saved per-device traffic samples.";
'@
    $initialize = $initialize.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($recentBinding, $recentBinding + [string][char]10 + $initialize)
}

# Refresh domain analytics once persisted history has loaded.
$loadMarker = '            foreach (var item in _store.LoadRecent(5000))' + [string][char]10 + '                _events.Add(item);'
if (-not $main.Contains('            RefreshDomainAnalytics();' + [string][char]10 + '            _monitor.DomainObserved')) {
    if (-not $main.Contains($loadMarker)) { throw 'Could not locate initial DNS history load.' }
    $main = $main.Replace($loadMarker, $loadMarker + [string][char]10 + '            RefreshDomainAnalytics();')
}

# Update the analytics view whenever a new DNS event arrives.
$domainUpdateMarker = '                AddOrUpdateDevice(item.DeviceIp, item.Timestamp);'
if (-not $main.Contains('                RefreshDomainAnalytics();' + [string][char]10 + '                UpdateCounts();')) {
    if (-not $main.Contains($domainUpdateMarker)) { throw 'Could not locate the live DNS event update block.' }
    $main = $main.Replace($domainUpdateMarker, $domainUpdateMarker + [string][char]10 + '                RefreshDomainAnalytics();')
}

# Record traffic rates only from the real router response; no synthetic rates are generated.
$presenceApply = '            _devicePresence.Apply(found);'
if (-not $main.Contains('            RecordTrafficSnapshot(found);')) {
    if (-not $main.Contains($presenceApply)) { throw 'Could not locate the successful router snapshot update.' }
    $main = $main.Replace($presenceApply, $presenceApply + [string][char]10 +
        '            RecordTrafficSnapshot(found);' + [string][char]10 +
        '            RefreshDomainAnalytics();')
}

# Enable the optional auto-refresh control only after a router login succeeds.
$connectSuccessMarker = '                RouterPasswordBox.Clear();'
if (-not $main.Contains('                RouterAutoRefreshCheckBox.IsEnabled = true;')) {
    if (-not $main.Contains($connectSuccessMarker)) { throw 'Could not find the successful router connection block.' }
    $main = $main.Replace($connectSuccessMarker, $connectSuccessMarker + [string][char]10 +
        '                RouterAutoRefreshCheckBox.IsEnabled = true;')
}

$methodMarker = '        private void RefreshDevices()'
if (-not $main.Contains('private void RefreshDomainAnalytics()')) {
    if (-not $main.Contains($methodMarker)) { throw 'Could not find insertion point for network analytics methods.' }
    $methods = @'
        private void RefreshDomainDeviceIdentitySnapshot()
        {
            var snapshot = new Dictionary<string, DomainDeviceIdentity>(StringComparer.OrdinalIgnoreCase);

            foreach (DeviceRecord device in _devices)
            {
                if (String.IsNullOrWhiteSpace(device.IpAddress)) continue;
                snapshot[device.IpAddress.Trim()] = new DomainDeviceIdentity
                {
                    MacAddress = device.MacAddress ?? String.Empty,
                    DeviceName = device.DeviceName ?? String.Empty
                };
            }

            foreach (DevicePresenceRecord device in _devicePresence.Items)
            {
                if (String.IsNullOrWhiteSpace(device.IpAddress)) continue;
                snapshot[device.IpAddress.Trim()] = new DomainDeviceIdentity
                {
                    MacAddress = device.MacAddress ?? String.Empty,
                    DeviceName = device.DeviceName ?? String.Empty
                };
            }

            // Publish a completed snapshot atomically; DNS callbacks read this
            // immutable reference and never touch WPF collections.
            _domainDeviceIdentityByIp = snapshot;
        }

        private Dictionary<string, string> GetDomainDeviceNames()
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DeviceRecord device in _devices)
            {
                if (!String.IsNullOrWhiteSpace(device.IpAddress) &&
                    !String.IsNullOrWhiteSpace(device.DeviceName))
                    names[device.IpAddress] = device.DeviceName;
            }

            foreach (DevicePresenceRecord device in _devicePresence.Items)
            {
                if (!String.IsNullOrWhiteSpace(device.IpAddress) &&
                    !String.IsNullOrWhiteSpace(device.DeviceName))
                    names[device.IpAddress] = device.DeviceName;
            }

            return names;
        }

        private void PopulateDomainDeviceFilter()
        {
            if (_updatingDomainFilters || DomainDeviceFilter == null) return;

            string previous = DomainDeviceFilter.SelectedItem as string;
            var names = GetDomainDeviceNames();
            var devices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (DomainEvent item in _events)
            {
                string key = NetworkAnalytics.GetDeviceIdentityKey(item);
                if (String.IsNullOrWhiteSpace(key)) continue;
                string name = item.DeviceName;
                if (String.IsNullOrWhiteSpace(name))
                    names.TryGetValue(item.DeviceIp ?? String.Empty, out name);
                if (!devices.ContainsKey(key) ||
                    String.Equals(devices[key], "Unknown device", StringComparison.OrdinalIgnoreCase))
                    devices[key] = String.IsNullOrWhiteSpace(name) ? "Unknown device" : name;
            }

            foreach (DeviceRecord item in _devices)
            {
                string key = NetworkAnalytics.GetDeviceIdentityKey(item.MacAddress, item.IpAddress);
                if (String.IsNullOrWhiteSpace(key)) continue;
                string name = item.DeviceName;
                if (!devices.ContainsKey(key) ||
                    String.Equals(devices[key], "Unknown device", StringComparison.OrdinalIgnoreCase))
                    devices[key] = String.IsNullOrWhiteSpace(name) ? "Unknown device" : name;
            }

            foreach (DevicePresenceRecord item in _devicePresence.Items)
            {
                string key = NetworkAnalytics.GetDeviceIdentityKey(item.MacAddress, item.IpAddress);
                if (String.IsNullOrWhiteSpace(key)) continue;
                string name = item.DeviceName;
                if (!devices.ContainsKey(key) ||
                    String.Equals(devices[key], "Unknown device", StringComparison.OrdinalIgnoreCase))
                    devices[key] = String.IsNullOrWhiteSpace(name) ? "Unknown device" : name;
            }

            _updatingDomainFilters = true;
            try
            {
                DomainDeviceFilter.Items.Clear();
                DomainDeviceFilter.Items.Add("All devices");
                foreach (KeyValuePair<string, string> device in devices.OrderBy(
                    x => x.Key, StringComparer.OrdinalIgnoreCase))
                    DomainDeviceFilter.Items.Add(device.Key + " | " + device.Value);

                if (!String.IsNullOrWhiteSpace(previous) &&
                    DomainDeviceFilter.Items.Contains(previous))
                    DomainDeviceFilter.SelectedItem = previous;
                else
                    DomainDeviceFilter.SelectedIndex = 0;
            }
            finally
            {
                _updatingDomainFilters = false;
            }
        }

        private string GetSelectedDomainKey()
        {
            string selected = DomainDeviceFilter == null ? null : DomainDeviceFilter.SelectedItem as string;
            if (String.IsNullOrWhiteSpace(selected) ||
                String.Equals(selected, "All devices", StringComparison.OrdinalIgnoreCase))
                return String.Empty;

            int separator = selected.IndexOf(" | ", StringComparison.Ordinal);
            return separator > 0 ? selected.Substring(0, separator).Trim() : selected.Trim();
        }

        private DateTime? GetDomainTimeFilter()
        {
            if (DomainTimeFilter == null) return null;
            switch (DomainTimeFilter.SelectedIndex)
            {
                case 1: return DateTime.Now.AddHours(-1);
                case 2: return DateTime.Today;
                case 3: return DateTime.Now.AddHours(-24);
                case 4: return DateTime.Now.AddDays(-7);
                default: return null;
            }
        }

        private void RefreshDomainAnalytics()
        {
            if (DomainSummaryGrid == null || DomainsGrid == null) return;

            PopulateDomainDeviceFilter();
            RefreshDomainDeviceIdentitySnapshot();
            List<DomainEvent> filtered = NetworkAnalytics.FilterDomainEvents(
                _events, GetSelectedDomainKey(), DomainSearchBox == null ? String.Empty : DomainSearchBox.Text,
                GetDomainTimeFilter());

            _filteredDomainEvents.Clear();
            foreach (DomainEvent item in filtered.Take(2000))
                _filteredDomainEvents.Add(item);

            _domainSummary.Clear();
            foreach (DomainSummaryRecord item in NetworkAnalytics.SummarizeDomains(filtered, GetDomainDeviceNames()))
                _domainSummary.Add(item);

            if (DomainResultSummary != null)
                DomainResultSummary.Text = filtered.Count + " DNS request(s) match the selected filters. A DNS lookup is not proof that a page was opened.";
        }

        private void DomainFilters_Changed(object sender, TextChangedEventArgs e)
        {
            if (!_updatingDomainFilters)
                RefreshDomainAnalytics();
        }

        private void DomainDeviceFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_updatingDomainFilters)
                RefreshDomainAnalytics();
        }

        private void ExportDomainsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Export DNS request history",
                    Filter = "CSV files (*.csv)|*.csv",
                    FileName = "NetWatch-Domain-Requests.csv"
                };
                if (dialog.ShowDialog(this) != true) return;

                var lines = new List<string> { "timestamp,device_name,device_ip,device_mac,domain,record_type" };
                foreach (DomainEvent item in _filteredDomainEvents)
                {
                    lines.Add(String.Join(",", new[]
                    {
                        CsvExportCell(item.Timestamp.ToString("o", System.Globalization.CultureInfo.InvariantCulture)),
                        CsvExportCell(item.DeviceName),
                        CsvExportCell(item.DeviceIp),
                        CsvExportCell(item.DeviceMac),
                        CsvExportCell(item.Domain),
                        CsvExportCell(item.RecordType)
                    }));
                }

                System.IO.File.WriteAllLines(dialog.FileName, lines, new System.Text.UTF8Encoding(false));
                DomainResultSummary.Text = "Exported " + _filteredDomainEvents.Count + " DNS request(s).";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not export DNS history: " + ex.Message, "NetWatch",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RecordTrafficSnapshot(IList<HuaweiRouterDevice> found)
        {
            int recorded = _trafficHistory.AppendSnapshot(found, DateTime.Now);
            if (recorded > 0)
            {
                _trafficSamples.Clear();
                foreach (DeviceTrafficSample sample in _trafficHistory.LoadRecent(500))
                    _trafficSamples.Add(sample);

                TrafficSummaryText.Text = "The router supplied per-device traffic rates for " + recorded +
                    " device(s) in the latest refresh. Rates are instantaneous bytes per second, not total data usage.";
            }
            else if (_trafficSamples.Count == 0)
            {
                TrafficSummaryText.Text = "The router did not supply per-device traffic counters in this refresh. NetWatch will not estimate or invent per-device speeds.";
            }
            else
            {
                TrafficSummaryText.Text = "No new per-device traffic counters were supplied in this refresh. Showing saved rate samples from earlier router responses.";
            }
        }

        private void RouterAutoRefreshCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_routerAutoRefreshTimer == null) return;

            if (RouterAutoRefreshCheckBox.IsChecked == true)
            {
                if (_huaweiRouter == null)
                {
                    RouterAutoRefreshStatusText.Text = "Connect to the router before enabling automatic refresh.";
                    return;
                }
                StartRouterAutoRefresh();
            }
            else
            {
                _routerAutoRefreshTimer.Stop();
                if (RouterAutoRefreshStatusText != null)
                    RouterAutoRefreshStatusText.Text = "Automatic refresh is off.";
            }
        }

        private void RouterAutoRefreshIntervalBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_routerAutoRefreshTimer != null && RouterAutoRefreshCheckBox != null &&
                RouterAutoRefreshCheckBox.IsChecked == true && _huaweiRouter != null)
                StartRouterAutoRefresh();
        }

        private void StartRouterAutoRefresh()
        {
            int seconds = 30;
            if (RouterAutoRefreshIntervalBox.SelectedIndex == 0) seconds = 15;
            else if (RouterAutoRefreshIntervalBox.SelectedIndex == 2) seconds = 60;

            _routerAutoRefreshTimer.Interval = TimeSpan.FromSeconds(seconds);
            _routerAutoRefreshTimer.Start();
            RouterAutoRefreshStatusText.Text = "Refreshing every " + seconds + " seconds.";
        }

        private void RouterAutoRefreshTimer_Tick(object sender, EventArgs e)
        {
            if (_huaweiRouter == null || _routerSyncInProgress) return;
            HuaweiRefreshButton_Click(this, new RoutedEventArgs());
        }

        private static string CsvExportCell(string value)
        {
            return "\"" + (value ?? String.Empty).Replace("\"", "\"\"") + "\"";
        }

        private void ExportTrafficHistoryButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Export router traffic samples",
                    Filter = "CSV files (*.csv)|*.csv",
                    FileName = "NetWatch-Traffic-History.csv"
                };
                if (dialog.ShowDialog(this) != true) return;

                var lines = new List<string> { "timestamp,device_name,device_ip,mac_address,download_bytes_per_second,upload_bytes_per_second" };
                foreach (DeviceTrafficSample item in _trafficSamples)
                {
                    lines.Add(String.Join(",", new[]
                    {
                        CsvExportCell(item.Timestamp.ToString("o", System.Globalization.CultureInfo.InvariantCulture)),
                        CsvExportCell(item.DeviceName),
                        CsvExportCell(item.DeviceIp),
                        CsvExportCell(item.MacAddress),
                        item.DownloadBytesPerSecond.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        item.UploadBytesPerSecond.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    }));
                }

                System.IO.File.WriteAllLines(dialog.FileName, lines, new System.Text.UTF8Encoding(false));
                TrafficSummaryText.Text = "Exported " + _trafficSamples.Count + " traffic sample(s).";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not export traffic history: " + ex.Message, "NetWatch",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

'@
    $methods = $methods.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $main = $main.Replace($methodMarker, $methods + [string][char]10 + [string][char]10 + $methodMarker)
}

$refreshStart = $main.IndexOf('        private void RefreshDevices()')
$refreshEnd = $main.IndexOf('        private void AddOrUpdateDevice(', $refreshStart)
if ($refreshStart -lt 0 -or $refreshEnd -le $refreshStart) { throw 'Could not delimit RefreshDevices() for identity snapshot refresh.' }
$refreshMethod = $main.Substring($refreshStart, $refreshEnd - $refreshStart)
if (-not $refreshMethod.Contains('RefreshDomainDeviceIdentitySnapshot();')) {
    $refreshUpdateMarker = '            UpdateCounts();'
    if (-not $refreshMethod.Contains($refreshUpdateMarker)) { throw 'Could not find RefreshDevices() completion marker.' }
    $refreshMethod = $refreshMethod.Replace($refreshUpdateMarker,
        '            RefreshDomainDeviceIdentitySnapshot();' + [string][char]10 + $refreshUpdateMarker)
    $main = $main.Substring(0, $refreshStart) + $refreshMethod + $main.Substring($refreshEnd)
}

# Shut down background polling and the authenticated router client when the window closes.
$closedMarker = '            _monitor.Stop();'
if (-not $main.Contains('if (_routerAutoRefreshTimer != null) _routerAutoRefreshTimer.Stop();')) {
    if (-not $main.Contains($closedMarker)) { throw 'Could not locate MainWindow shutdown handler.' }
    $main = $main.Replace($closedMarker,
        '            if (_routerAutoRefreshTimer != null) _routerAutoRefreshTimer.Stop();' + [string][char]10 +
        '            if (_huaweiRouter != null) _huaweiRouter.Dispose();' + [string][char]10 +
        $closedMarker)
}

[IO.File]::WriteAllText($mainPath, $main, (New-Object System.Text.UTF8Encoding($false)))

# Replace the simple Domains tab with per-device summaries, filters and recent DNS lookups.
$xamlPath = Join-Path $source 'MainWindow.xaml'
$xaml = [IO.File]::ReadAllText($xamlPath)
$domainStart = $xaml.IndexOf('            <TabItem Header="Domains">')
$setupStart = $xaml.IndexOf('            <TabItem Header="Setup &amp; limits">', $domainStart)
if ($domainStart -lt 0 -or $setupStart -lt 0) {
    throw 'Could not locate the Domains tab and following Setup & limits tab.'
}

$domainTab = @'
            <TabItem Header="Domains">
                <Grid Margin="18">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="1.25*"/>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="1.6*"/>
                    </Grid.RowDefinitions>
                    <StackPanel Grid.Row="0">
                        <TextBlock Text="Domain activity by device" FontSize="22" FontWeight="SemiBold" Foreground="#172033"/>
                        <TextBlock Text="Shows DNS lookup requests received by NetWatch. It does not show full URLs, page contents, or prove that a website opened. Devices that use another DNS path, encrypted DNS, a VPN, or cached answers may not appear."
                                   Foreground="#64748B" Margin="0,6,0,8" TextWrapping="Wrap"/>
                    </StackPanel>
                    <WrapPanel Grid.Row="1" Margin="0,0,0,8" VerticalAlignment="Center">
                        <StackPanel Margin="0,0,12,6">
                            <TextBlock Text="Device" Foreground="#536174" Margin="0,0,0,3"/>
                            <ComboBox x:Name="DomainDeviceFilter" Width="240" Height="30"
                                      SelectionChanged="DomainDeviceFilter_SelectionChanged"/>
                        </StackPanel>
                        <StackPanel Margin="0,0,12,6">
                            <TextBlock Text="Search domain" Foreground="#536174" Margin="0,0,0,3"/>
                            <TextBox x:Name="DomainSearchBox" Width="220" Height="30" Padding="6,2"
                                     TextChanged="DomainFilters_Changed"/>
                        </StackPanel>
                        <StackPanel Margin="0,0,12,6">
                            <TextBlock Text="Time range" Foreground="#536174" Margin="0,0,0,3"/>
                            <ComboBox x:Name="DomainTimeFilter" Width="150" Height="30"
                                      SelectionChanged="DomainDeviceFilter_SelectionChanged">
                                <ComboBoxItem Content="All time"/>
                                <ComboBoxItem Content="Last hour"/>
                                <ComboBoxItem Content="Today"/>
                                <ComboBoxItem Content="Last 24 hours"/>
                                <ComboBoxItem Content="Last 7 days"/>
                            </ComboBox>
                        </StackPanel>
                        <Button Content="Export filtered CSV" Click="ExportDomainsButton_Click"
                                Padding="12,6" VerticalAlignment="Bottom" Margin="0,0,0,6"/>
                    </WrapPanel>
                    <DataGrid x:Name="DomainSummaryGrid" Grid.Row="2" AutoGenerateColumns="False"
                              IsReadOnly="True" CanUserAddRows="False" Margin="0,0,0,8">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Device" Binding="{Binding DeviceName}" Width="170"/>
                            <DataGridTextColumn Header="Device IP" Binding="{Binding DeviceIp}" Width="140"/>
                            <DataGridTextColumn Header="Domain" Binding="{Binding Domain}" Width="*"/>
                            <DataGridTextColumn Header="Requests" Binding="{Binding RequestCountText}" Width="90"/>
                            <DataGridTextColumn Header="Last requested" Binding="{Binding LastSeenText}" Width="165"/>
                        </DataGrid.Columns>
                    </DataGrid>
                    <TextBlock x:Name="DomainResultSummary" Grid.Row="3" Text="Recent DNS requests"
                               Foreground="#475569" FontWeight="SemiBold" Margin="0,2,0,6"/>
                    <DataGrid x:Name="DomainsGrid" Grid.Row="4" AutoGenerateColumns="False"
                              IsReadOnly="True" CanUserAddRows="False">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Time" Binding="{Binding TimeText}" Width="175"/>
                            <DataGridTextColumn Header="Device IP" Binding="{Binding DeviceIp}" Width="140"/>
                            <DataGridTextColumn Header="Domain" Binding="{Binding Domain}" Width="*"/>
                            <DataGridTextColumn Header="DNS type" Binding="{Binding RecordType}" Width="100"/>
                        </DataGrid.Columns>
                    </DataGrid>
                </Grid>
            </TabItem>

'@
$domainTab = $domainTab.Replace(([string][char]13 + [string][char]10), [string][char]10)
if (-not $domainTab.Contains('Binding="{Binding DeviceMac}"')) {
    $summaryStart = $domainTab.IndexOf('<DataGrid x:Name="DomainSummaryGrid"')
    $recentStart = $domainTab.IndexOf('<DataGrid x:Name="DomainsGrid"')
    if ($summaryStart -lt 0 -or $recentStart -le $summaryStart) { throw 'Could not delimit domain summary and recent-event grids.' }

    $summarySection = $domainTab.Substring($summaryStart, $recentStart - $summaryStart)
    $summaryIpColumn = '                            <DataGridTextColumn Header="Device IP" Binding="{Binding DeviceIp}" Width="140"/>'
    if (-not $summarySection.Contains($summaryIpColumn)) { throw 'Could not find domain summary Device IP column.' }
    $summarySection = $summarySection.Replace($summaryIpColumn, $summaryIpColumn + [string][char]10 +
        '                            <DataGridTextColumn Header="Device MAC" Binding="{Binding DeviceMac}" Width="165"/>')
    $domainTab = $domainTab.Substring(0, $summaryStart) + $summarySection + $domainTab.Substring($recentStart)

    $recentStart = $domainTab.IndexOf('<DataGrid x:Name="DomainsGrid"')
    $recentEnd = $domainTab.IndexOf('</DataGrid>', $recentStart)
    if ($recentStart -lt 0 -or $recentEnd -le $recentStart) { throw 'Could not delimit the recent DNS event grid.' }
    $recentSection = $domainTab.Substring($recentStart, $recentEnd - $recentStart)
    $recentColumns = '                            <DataGridTextColumn Header="Time" Binding="{Binding TimeText}" Width="175"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Device IP" Binding="{Binding DeviceIp}" Width="140"/>'
    if (-not $recentSection.Contains($recentColumns)) { throw 'Could not locate recent DNS event columns.' }
    $recentSection = $recentSection.Replace($recentColumns,
        '                            <DataGridTextColumn Header="Time" Binding="{Binding TimeText}" Width="175"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Device" Binding="{Binding DeviceName}" Width="150"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Device IP" Binding="{Binding DeviceIp}" Width="130"/>' + [string][char]10 +
        '                            <DataGridTextColumn Header="Device MAC" Binding="{Binding DeviceMac}" Width="160"/>')
    $domainTab = $domainTab.Substring(0, $recentStart) + $recentSection + $domainTab.Substring($recentEnd)
}
$xaml = $xaml.Substring(0, $domainStart) + $domainTab + $xaml.Substring($setupStart)

# Insert a traffic history screen before Setup & limits.
if (-not $xaml.Contains('<TabItem Header="Traffic">')) {
    $setupMarker = '            <TabItem Header="Setup &amp; limits">'
    if (-not $xaml.Contains($setupMarker)) { throw 'Could not find Setup & limits tab for Traffic tab insertion.' }
    $trafficTab = @'
            <TabItem Header="Traffic">
                <Grid Margin="18">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto"/>
                        <RowDefinition Height="*"/>
                    </Grid.RowDefinitions>
                    <StackPanel>
                        <TextBlock Text="Per-device traffic rate history" FontSize="22" FontWeight="SemiBold" Foreground="#172033"/>
                        <TextBlock x:Name="TrafficSummaryText" Text="Connect to the Huawei router and refresh to see whether it supplies per-device traffic counters."
                                   Foreground="#64748B" Margin="0,6,0,8" TextWrapping="Wrap"/>
                        <Button Content="Export traffic history CSV" Click="ExportTrafficHistoryButton_Click"
                                Padding="12,6" HorizontalAlignment="Left" Margin="0,0,0,8"/>
                    </StackPanel>
                    <DataGrid x:Name="TrafficHistoryGrid" Grid.Row="1" AutoGenerateColumns="False"
                              IsReadOnly="True" CanUserAddRows="False">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Sample time" Binding="{Binding TimeText}" Width="175"/>
                            <DataGridTextColumn Header="Device" Binding="{Binding DeviceName}" Width="180"/>
                            <DataGridTextColumn Header="IP address" Binding="{Binding DeviceIp}" Width="140"/>
                            <DataGridTextColumn Header="MAC address" Binding="{Binding MacAddress}" Width="180"/>
                            <DataGridTextColumn Header="Download rate" Binding="{Binding DownloadRateText}" Width="125"/>
                            <DataGridTextColumn Header="Upload rate" Binding="{Binding UploadRateText}" Width="125"/>
                        </DataGrid.Columns>
                    </DataGrid>
                </Grid>
            </TabItem>

'@
    $trafficTab = $trafficTab.Replace(([string][char]13 + [string][char]10), [string][char]10)
    $xaml = $xaml.Replace($setupMarker, $trafficTab + $setupMarker)
}

# Add opt-in automatic router refresh controls in the existing Huawei Router tab.
$routerStatus = '                        <TextBlock x:Name="RouterStatusText" Text="Not connected. The router list is read only until you connect." TextWrapping="Wrap" Foreground="#475569" Margin="0,0,0,6"/>'
if (-not $xaml.Contains('x:Name="RouterAutoRefreshCheckBox"')) {
    if (-not $xaml.Contains($routerStatus)) { throw 'Could not locate RouterStatusText in Huawei Router tab.' }
    $autoRefreshControls = @'
                        <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
                            <CheckBox x:Name="RouterAutoRefreshCheckBox" Content="Auto-refresh" IsEnabled="False"
                                      Checked="RouterAutoRefreshCheckBox_Changed" Unchecked="RouterAutoRefreshCheckBox_Changed"
                                      VerticalAlignment="Center" Margin="0,0,10,0"/>
                            <TextBlock Text="Every" VerticalAlignment="Center" Margin="0,0,6,0" Foreground="#536174"/>
                            <ComboBox x:Name="RouterAutoRefreshIntervalBox" Width="115" Height="28" SelectedIndex="1"
                                      SelectionChanged="RouterAutoRefreshIntervalBox_SelectionChanged">
                                <ComboBoxItem Content="15 seconds"/>
                                <ComboBoxItem Content="30 seconds"/>
                                <ComboBoxItem Content="60 seconds"/>
                            </ComboBox>
                            <TextBlock x:Name="RouterAutoRefreshStatusText" Text="Automatic refresh is off."
                                       VerticalAlignment="Center" Margin="10,0,0,0" Foreground="#64748B"/>
                        </StackPanel>
'@
    $autoRefreshControls = $autoRefreshControls.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
    $xaml = $xaml.Replace($routerStatus, $autoRefreshControls + [string][char]10 + $routerStatus)
}

[IO.File]::WriteAllText($xamlPath, $xaml, (New-Object System.Text.UTF8Encoding($false)))

# Preserve the established project version while bumping the patch feature release.
$assemblyPath = Join-Path $source 'Properties\AssemblyInfo.cs'
$assembly = [IO.File]::ReadAllText($assemblyPath)
$assembly = $assembly.Replace('0.5.14.0', '0.5.15.0')
[IO.File]::WriteAllText($assemblyPath, $assembly, (New-Object System.Text.UTF8Encoding($false)))

Write-Host 'Applied NetWatch 0.5.15 domain analytics, traffic history, CSV exports and optional router auto-refresh.'
