using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NetWatch
{
    public sealed class DomainDeviceIdentity
    {
        public string MacAddress { get; set; }
        public string DeviceName { get; set; }
    }

    public sealed class DomainSummaryRecord
    {
        public string DeviceName { get; set; }
        public string DeviceIp { get; set; }
        public string DeviceMac { get; set; }
        public string Domain { get; set; }
        public int RequestCount { get; set; }
        public DateTime LastSeen { get; set; }

        public string RequestCountText { get { return RequestCount.ToString("N0", CultureInfo.CurrentCulture); } }
        public string LastSeenText { get { return LastSeen.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture); } }
    }

    public sealed class DeviceTrafficSample
    {
        public DateTime Timestamp { get; set; }
        public string DeviceName { get; set; }
        public string DeviceIp { get; set; }
        public string MacAddress { get; set; }
        public long DownloadBytesPerSecond { get; set; }
        public long UploadBytesPerSecond { get; set; }

        public string TimeText { get { return Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture); } }
        public string DownloadRateText { get { return FormatRate(DownloadBytesPerSecond); } }
        public string UploadRateText { get { return FormatRate(UploadBytesPerSecond); } }

        private static string FormatRate(long value)
        {
            if (value < 0) return "—";
            if (value >= 1024L * 1024L)
                return (value / (1024d * 1024d)).ToString("0.00", CultureInfo.CurrentCulture) + " MB/s";
            if (value >= 1024L)
                return (value / 1024d).ToString("0.0", CultureInfo.CurrentCulture) + " KB/s";
            return value.ToString("N0", CultureInfo.CurrentCulture) + " B/s";
        }
    }

    public static class NetworkAnalytics
    {
        public static string GetDeviceIdentityKey(string macAddress, string ipAddress)
        {
            string mac = (macAddress ?? String.Empty).Trim()
                .Replace(":", String.Empty).Replace("-", String.Empty);
            if (mac.Length == 12 && mac.All(Uri.IsHexDigit) &&
                !String.Equals(mac, "000000000000", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(mac, "ffffffffffff", StringComparison.OrdinalIgnoreCase))
                return "MAC:" + mac.ToUpperInvariant();

            string ip = (ipAddress ?? String.Empty).Trim();
            return String.IsNullOrWhiteSpace(ip) ? String.Empty : "IP:" + ip.ToUpperInvariant();
        }

        public static string GetDeviceIdentityKey(DomainEvent item)
        {
            return item == null ? String.Empty : GetDeviceIdentityKey(item.DeviceMac, item.DeviceIp);
        }

        public static List<DomainEvent> FilterDomainEvents(
            IEnumerable<DomainEvent> events,
            string deviceKey,
            string domainSearch,
            DateTime? since)
        {
            string selectedKey = (deviceKey ?? String.Empty).Trim();
            string search = (domainSearch ?? String.Empty).Trim();
            bool legacyIpFilter = selectedKey.Length > 0 &&
                !selectedKey.StartsWith("MAC:", StringComparison.OrdinalIgnoreCase) &&
                !selectedKey.StartsWith("IP:", StringComparison.OrdinalIgnoreCase);

            return (events ?? Enumerable.Empty<DomainEvent>())
                .Where(e => e != null)
                .Where(e => String.IsNullOrEmpty(selectedKey) ||
                    String.Equals(GetDeviceIdentityKey(e), selectedKey, StringComparison.OrdinalIgnoreCase) ||
                    (legacyIpFilter && String.Equals(e.DeviceIp, selectedKey, StringComparison.OrdinalIgnoreCase)))
                .Where(e => String.IsNullOrEmpty(search) ||
                    (e.Domain ?? String.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(e => !since.HasValue || e.Timestamp >= since.Value)
                .OrderByDescending(e => e.Timestamp)
                .ToList();
        }

        public static List<DomainSummaryRecord> SummarizeDomains(
            IEnumerable<DomainEvent> events,
            IDictionary<string, string> deviceNames)
        {
            var names = deviceNames ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return (events ?? Enumerable.Empty<DomainEvent>())
                .Where(e => e != null && !String.IsNullOrWhiteSpace(e.Domain))
                .GroupBy(e => GetDeviceIdentityKey(e) + "\n" + e.Domain.Trim().ToLowerInvariant())
                .Select(group =>
                {
                    DomainEvent latest = group.OrderByDescending(e => e.Timestamp).First();
                    string ip = (latest.DeviceIp ?? String.Empty).Trim();
                    string mac = (latest.DeviceMac ?? String.Empty).Trim();
                    string deviceName = (latest.DeviceName ?? String.Empty).Trim();
                    string inventoryName;
                    if (String.IsNullOrWhiteSpace(deviceName))
                    {
                        if (!names.TryGetValue(ip, out inventoryName) || String.IsNullOrWhiteSpace(inventoryName))
                            deviceName = "Unknown device";
                        else
                            deviceName = inventoryName;
                    }

                    return new DomainSummaryRecord
                    {
                        DeviceIp = ip,
                        DeviceMac = mac,
                        DeviceName = deviceName,
                        Domain = latest.Domain.Trim(),
                        RequestCount = group.Count(),
                        LastSeen = group.Max(e => e.Timestamp)
                    };
                })
                .OrderByDescending(x => x.RequestCount)
                .ThenByDescending(x => x.LastSeen)
                .ThenBy(x => x.DeviceMac, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.DeviceIp, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    /// <summary>
    /// Stores router-supplied per-device rates. These are instantaneous
    /// byte-per-second samples, not cumulative byte counters or total usage.
    /// </summary>
    public sealed class TrafficHistoryStore
    {
        private const int MaximumRows = 20000;
        private readonly string _filePath;
        private readonly object _sync = new object();

        public TrafficHistoryStore()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NetWatch", "traffic-history.csv"))
        {
        }

        public TrafficHistoryStore(string filePath)
        {
            if (String.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("A traffic history path is required.", "filePath");
            _filePath = filePath;
        }

        public int AppendSnapshot(IEnumerable<HuaweiRouterDevice> devices, DateTime timestamp)
        {
            if (devices == null) throw new ArgumentNullException("devices");

            var samples = devices
                .Where(d => d != null &&
                    d.TrafficReceiveRateBytesPerSecond.HasValue &&
                    d.TrafficSendRateBytesPerSecond.HasValue)
                .Select(d => new DeviceTrafficSample
                {
                    Timestamp = timestamp,
                    DeviceName = String.IsNullOrWhiteSpace(d.Host) ? "Unknown device" : d.Host,
                    DeviceIp = d.IpAddress ?? String.Empty,
                    MacAddress = d.MacAddress ?? String.Empty,
                    DownloadBytesPerSecond = Math.Max(0, d.TrafficReceiveRateBytesPerSecond ?? 0),
                    UploadBytesPerSecond = Math.Max(0, d.TrafficSendRateBytesPerSecond ?? 0)
                })
                .ToList();

            if (samples.Count == 0) return 0;

            lock (_sync)
            {
                string folder = Path.GetDirectoryName(_filePath);
                if (!String.IsNullOrWhiteSpace(folder))
                    Directory.CreateDirectory(folder);

                bool writeHeader = !File.Exists(_filePath) || new FileInfo(_filePath).Length == 0;
                using (var writer = new StreamWriter(_filePath, true, new UTF8Encoding(false)))
                {
                    if (writeHeader)
                        writer.WriteLine("timestamp,device_name,device_ip,mac_address,download_bytes_per_second,upload_bytes_per_second");

                    foreach (DeviceTrafficSample sample in samples)
                    {
                        writer.WriteLine(String.Join(",", new[]
                        {
                            Csv(sample.Timestamp.ToString("o", CultureInfo.InvariantCulture)),
                            Csv(sample.DeviceName),
                            Csv(sample.DeviceIp),
                            Csv(sample.MacAddress),
                            sample.DownloadBytesPerSecond.ToString(CultureInfo.InvariantCulture),
                            sample.UploadBytesPerSecond.ToString(CultureInfo.InvariantCulture)
                        }));
                    }
                }

                TrimIfNeeded();
            }

            return samples.Count;
        }

        public List<DeviceTrafficSample> LoadRecent(int limit)
        {
            var result = new List<DeviceTrafficSample>();
            if (limit <= 0) return result;

            lock (_sync)
            {
                if (!File.Exists(_filePath)) return result;

                foreach (string line in File.ReadAllLines(_filePath).Skip(1).Reverse())
                {
                    if (result.Count >= limit) break;
                    string[] fields = ParseCsvLine(line);
                    if (fields.Length != 6) continue;

                    DateTime timestamp;
                    long download;
                    long upload;
                    if (!DateTime.TryParse(fields[0], CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out timestamp) ||
                        !Int64.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out download) ||
                        !Int64.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out upload) ||
                        download < 0 || upload < 0)
                        continue;

                    result.Add(new DeviceTrafficSample
                    {
                        Timestamp = timestamp,
                        DeviceName = fields[1],
                        DeviceIp = fields[2],
                        MacAddress = fields[3],
                        DownloadBytesPerSecond = download,
                        UploadBytesPerSecond = upload
                    });
                }
            }

            return result;
        }

        private void TrimIfNeeded()
        {
            try
            {
                if (!File.Exists(_filePath) || new FileInfo(_filePath).Length < 2 * 1024 * 1024)
                    return;

                string[] lines = File.ReadAllLines(_filePath);
                if (lines.Length <= MaximumRows + 1) return;

                string[] retained = new[] { lines[0] }
                    .Concat(lines.Skip(Math.Max(1, lines.Length - MaximumRows)))
                    .ToArray();
                string temporary = _filePath + ".tmp";
                File.WriteAllLines(temporary, retained, new UTF8Encoding(false));
                File.Copy(temporary, _filePath, true);
                File.Delete(temporary);
            }
            catch
            {
                // History trimming must never interrupt live router synchronization.
            }
        }

        private static string Csv(string value)
        {
            return "\"" + (value ?? String.Empty).Replace("\"", "\"\"") + "\"";
        }

        private static string[] ParseCsvLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            bool quoted = false;

            for (int i = 0; i < (line ?? String.Empty).Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = !quoted;
                    }
                }
                else if (c == ',' && !quoted)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }

            fields.Add(current.ToString());
            return fields.ToArray();
        }
    }
}