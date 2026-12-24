$ErrorActionPreference = 'Stop'

$source = Join-Path $env:SOURCE_DIR 'src\NetWatch'
if (-not (Test-Path (Join-Path $source 'NetWatch.csproj'))) {
    throw "NetWatch project not found under SOURCE_DIR: $env:SOURCE_DIR"
}

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\DeviceNameResolver.cs') -Destination (Join-Path $source 'DeviceNameResolver.cs') -Force

$projectPath = Join-Path $source 'NetWatch.csproj'
$project = [IO.File]::ReadAllText($projectPath)
if (-not $project.Contains('<Compile Include="DeviceNameResolver.cs"/>')) {
    $project = $project.Replace(
        '<Compile Include="ArpScanner.cs"/>',
        '<Compile Include="ArpScanner.cs"/>' + [Environment]::NewLine + '    <Compile Include="DeviceNameResolver.cs"/>')
    if (-not $project.Contains('<Compile Include="DeviceNameResolver.cs"/>')) {
        throw 'Could not add DeviceNameResolver.cs to the project file.'
    }
}
[IO.File]::WriteAllText($projectPath, $project, (New-Object System.Text.UTF8Encoding($false)))

$mainPath = Join-Path $source 'MainWindow.xaml.cs'
$main = [IO.File]::ReadAllText($mainPath).Replace(([string][char]13 + [string][char]10), [string][char]10)
if (-not $main.Contains('using System.Threading.Tasks;')) {
    $main = $main.Replace('using System.Windows.Threading;', 'using System.Windows.Threading;' + [string][char]10 + 'using System.Threading.Tasks;')
}
$fieldMarker = '        private readonly DomainEventStore _store = new DomainEventStore();'
if (-not $main.Contains('_nameLookupsInProgress')) {
    if (-not $main.Contains($fieldMarker)) { throw 'Could not find the DomainEventStore field in MainWindow.xaml.cs.' }
    $main = $main.Replace($fieldMarker, $fieldMarker + [string][char]10 + '        private readonly HashSet<string> _nameLookupsInProgress = new HashSet<string>(StringComparer.OrdinalIgnoreCase);' + [string][char]10 + '        private readonly HashSet<string> _nameLookupsAttempted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);')
}

$refreshOld = @'
            foreach (var d in known.Values.OrderBy(x => x.IpAddress))
                _devices.Add(d);

            UpdateCounts();
'@
$refreshOld = $refreshOld.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
$refreshNew = @'
            foreach (var d in known.Values.OrderBy(x => x.IpAddress))
                _devices.Add(d);

            _nameLookupsAttempted.Clear();
            ResolveDeviceNames();
            UpdateCounts();
'@
$refreshNew = $refreshNew.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
if (-not $main.Contains('ResolveDeviceNames();')) {
    if (-not $main.Contains($refreshOld)) { throw 'Could not locate the RefreshDevices population block.' }
    $main = $main.Replace($refreshOld, $refreshNew)
}

$updateOld = @'
            else if (timestamp > item.LastSeen)
            {
                item.LastSeen = timestamp;
                DevicesGrid.Items.Refresh();
            }
        }

        private void UpdateCounts()
'@
$updateOld = $updateOld.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
$method = @'
            else if (timestamp > item.LastSeen)
            {
                item.LastSeen = timestamp;
                DevicesGrid.Items.Refresh();
            }
        }

        private void ResolveDeviceNames()
        {
            // Name lookups run in the background so a slow or unreachable device
            // never blocks the WPF interface.
            foreach (var device in _devices.Where(d =>
                String.IsNullOrWhiteSpace(d.DeviceName) ||
                String.Equals(d.DeviceName, "Unknown", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (_nameLookupsInProgress.Contains(device.IpAddress))
                    continue;
                if (!_nameLookupsAttempted.Add(device.IpAddress))
                    continue;
                if (!_nameLookupsInProgress.Add(device.IpAddress))
                    continue;

                Task.Run(() => DeviceNameResolver.Resolve(device.IpAddress)).ContinueWith(task =>
                {
                    try
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _nameLookupsInProgress.Remove(device.IpAddress);
                            if (task.Status != TaskStatus.RanToCompletion ||
                                String.IsNullOrWhiteSpace(task.Result))
                                return;

                            var current = _devices.FirstOrDefault(x =>
                                String.Equals(x.IpAddress, device.IpAddress, StringComparison.OrdinalIgnoreCase));
                            if (current == null)
                                return;

                            current.DeviceName = task.Result;
                            DevicesGrid.Items.Refresh();
                        }));
                    }
                    catch { }
                });
            }
        }

        private void UpdateCounts()
'@
$method = $method.Replace(([string][char]13 + [string][char]10), [string][char]10).TrimEnd()
if (-not $main.Contains('private void ResolveDeviceNames()')) {
    if (-not $main.Contains($updateOld)) { throw 'Could not locate the AddOrUpdateDevice end block.' }
    $main = $main.Replace($updateOld, $method)
}
[IO.File]::WriteAllText($mainPath, $main, (New-Object System.Text.UTF8Encoding($false)))

$xamlPath = Join-Path $source 'MainWindow.xaml'
$xaml = [IO.File]::ReadAllText($xamlPath)
$xaml = $xaml.Replace(
    'Entries are limited to the IPv4 subnet selected for the configured upstream DNS route. ARP entries are observations and may be stale; unknown names are not guessed.',
    'Entries are limited to the selected IPv4 subnet. NetWatch tries DNS reverse lookup and Windows NetBIOS to identify device names; some devices do not publish a name.')
$xaml = $xaml.Replace(
    'NetWatch v0.5.1 includes a local DNS forwarding listener',
    'NetWatch v0.5.4 includes best-effort device-name lookup using DNS PTR records and Windows NetBIOS, plus a local DNS forwarding listener')
$xaml = $xaml.Replace('NetWatch v0.5.1 • DNS collection is opt-in', 'NetWatch v0.5.4 • DNS collection is opt-in')
[IO.File]::WriteAllText($xamlPath, $xaml, (New-Object System.Text.UTF8Encoding($false)))

Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'installer\NetWatch.iss') -Destination (Join-Path $env:SOURCE_DIR 'installer\NetWatch.iss') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\README-v0.5.4.md') -Destination (Join-Path $env:SOURCE_DIR 'README.md') -Force
Copy-Item -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'build\RELEASE-NOTES-v0.5.4.md') -Destination (Join-Path $env:SOURCE_DIR 'RELEASE-NOTES.md') -Force

Write-Host 'Applied NetWatch v0.5.4 device-name enhancement.'
