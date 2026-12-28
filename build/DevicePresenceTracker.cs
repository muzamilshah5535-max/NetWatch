using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NetWatch
{
    /// <summary>
    /// Router-reported device details plus local last-seen history.
    /// Online/offline comes from the Huawei USERDevice DevStatus field.
    /// </summary>
    public sealed class DevicePresenceRecord
    {
        public string Key { get; set; }
        public string DeviceName { get; set; }
        public string IpAddress { get; set; }
        public string MacAddress { get; set; }
        public string Connection { get; set; }
        public string PortType { get; set; }
        public string DevType { get; set; }
        public string DeviceType { get; set; }
        public string UserSpecifiedDeviceType { get; set; }
        public string ConnectionDuration { get; set; }
        public string Status { get; set; }
        public string LanCheck { get; set; } = "Unchecked";
        public string InternetCheck { get { return "Unknown"; } }
        public long? TrafficSendRateBytesPerSecond { get; set; }
        public long? TrafficReceiveRateBytesPerSecond { get; set; }
        public DateTime LastSeen { get; set; }

        public string DeviceTypeDisplay
        {
            get
            {
                if (IsUseful(DeviceType)) return DeviceType;
                if (IsUseful(UserSpecifiedDeviceType) && UserSpecifiedDeviceType != "0")
                    return UserSpecifiedDeviceType;
                return IsUseful(DevType) ? DevType : String.Empty;
            }
        }

        public string DownloadRateText { get { return FormatRate(TrafficReceiveRateBytesPerSecond); } }
        public string UploadRateText { get { return FormatRate(TrafficSendRateBytesPerSecond); } }

        public string LastSeenText
        {
            get
            {
                return LastSeen == DateTime.MinValue
                    ? "Not recorded"
                    : LastSeen.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture);
            }
        }

        private static string FormatRate(long? value)
        {
            return !value.HasValue || value.Value <= 0
                ? "—"
                : value.Value.ToString("N0", CultureInfo.CurrentCulture) + " B/s";
        }

        private static bool IsUseful(string value)
        {
            return !String.IsNullOrWhiteSpace(value) &&
                !String.Equals(value.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase) &&
                value.Trim() != "--";
        }
    }

    /// <summary>
    /// Keeps a local device inventory and last-seen-online history.
    /// Status is copied from the router's explicit DevStatus value. A missing
    /// row becomes Not listed; a failed router request must not call Apply.
    /// </summary>
    public sealed class DevicePresenceTracker
    {
        private readonly string _storagePath;

        public ObservableCollection<DevicePresenceRecord> Items { get; private set; }
        public int OnlineCount { get; private set; }
        public int OfflineCount { get; private set; }
        public int OtherCount { get; private set; }

        public string Summary
        {
            get
            {
                return "Online: " + OnlineCount +
                    "    Offline: " + OfflineCount +
                    "    Not verified: " + OtherCount +
                    "    |    Status is read from the router's DevStatus field.";
            }
        }

        public DevicePresenceTracker()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NetWatch", "device-presence.tsv"))
        {
        }

        public DevicePresenceTracker(string storagePath)
        {
            if (String.IsNullOrWhiteSpace(storagePath))
                throw new ArgumentException("A local device-history path is required.", "storagePath");

            _storagePath = storagePath;
            Items = new ObservableCollection<DevicePresenceRecord>();
            Load();
            Recount();
        }

        public void Apply(IEnumerable<HuaweiRouterDevice> snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException("snapshot");

            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            DateTime observedAt = DateTime.Now;

            foreach (HuaweiRouterDevice device in snapshot)
            {
                if (device == null)
                    continue;

                string key = CreateKey(device.MacAddress, device.IpAddress);
                if (String.IsNullOrWhiteSpace(key))
                    continue;

                present.Add(key);
                DevicePresenceRecord item = Items.FirstOrDefault(x =>
                    String.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));

                if (item == null)
                {
                    item = new DevicePresenceRecord
                    {
                        Key = key,
                        DeviceName = "Unknown",
                        IpAddress = String.Empty,
                        MacAddress = String.Empty,
                        Connection = String.Empty,
                        PortType = String.Empty,
                        DevType = String.Empty,
                        DeviceType = String.Empty,
                        UserSpecifiedDeviceType = String.Empty,
                        ConnectionDuration = String.Empty,
                        Status = "Not checked",
                        LastSeen = DateTime.MinValue
                    };
                    Items.Add(item);
                }

                if (IsUseful(device.Host))
                    item.DeviceName = device.Host.Trim();
                if (!String.IsNullOrWhiteSpace(device.IpAddress))
                    item.IpAddress = device.IpAddress.Trim();
                if (!String.IsNullOrWhiteSpace(device.MacAddress))
                    item.MacAddress = device.MacAddress.Trim();
                if (!String.IsNullOrWhiteSpace(device.Port))
                    item.Connection = device.Port.Trim();

                item.PortType = device.PortType ?? String.Empty;
                item.DevType = device.DevType ?? String.Empty;
                item.DeviceType = device.DeviceType ?? String.Empty;
                item.UserSpecifiedDeviceType = device.UserSpecifiedDeviceType ?? String.Empty;
                item.ConnectionDuration = device.ConnectionDuration ?? String.Empty;
                item.TrafficSendRateBytesPerSecond = device.TrafficSendRateBytesPerSecond;
                item.TrafficReceiveRateBytesPerSecond = device.TrafficReceiveRateBytesPerSecond;

                item.Status = HuaweiRouterClient.NormalizeDeviceStatus(device.Status);
                if (item.Status == "Online")
                    item.LastSeen = observedAt;
            }

            foreach (DevicePresenceRecord item in Items)
            {
                if (!present.Contains(item.Key))
                    item.Status = "Not listed";
            }

            Recount();
            Save();
        }

        private void Recount()
        {
            OnlineCount = Items.Count(x => x.Status == "Online");
            OfflineCount = Items.Count(x => x.Status == "Offline");
            OtherCount = Items.Count(x => x.Status != "Online" && x.Status != "Offline");
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_storagePath))
                    return;

                foreach (string line in File.ReadAllLines(_storagePath, Encoding.UTF8))
                {
                    if (String.IsNullOrWhiteSpace(line))
                        continue;

                    string[] fields = line.Split('\t');
                    if (fields.Length != 6 && fields.Length != 7 && fields.Length != 12)
                        continue;

                    bool currentFormat = fields.Length == 12;
                    bool hasDurationFormat = fields.Length == 7;
                    int timestampIndex = currentFormat ? 11 : (hasDurationFormat ? 6 : 5);

                    long binaryTime;
                    DateTime lastSeen = DateTime.MinValue;
                    if (Int64.TryParse(fields[timestampIndex], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out binaryTime))
                    {
                        try { lastSeen = DateTime.FromBinary(binaryTime); }
                        catch { lastSeen = DateTime.MinValue; }
                    }

                    string name = Decode(fields[0]);
                    string ip = Decode(fields[1]);
                    string mac = Decode(fields[2]);
                    string key = CreateKey(mac, ip);
                    if (String.IsNullOrWhiteSpace(key))
                        continue;

                    var item = new DevicePresenceRecord
                    {
                        Key = key,
                        DeviceName = String.IsNullOrWhiteSpace(name) ? "Unknown" : name,
                        IpAddress = ip,
                        MacAddress = mac,
                        Connection = Decode(fields[3]),
                        Status = "Not checked",
                        LastSeen = lastSeen
                    };

                    if (currentFormat)
                    {
                        item.PortType = Decode(fields[4]);
                        item.DevType = Decode(fields[5]);
                        item.DeviceType = Decode(fields[6]);
                        item.UserSpecifiedDeviceType = Decode(fields[7]);
                        item.ConnectionDuration = Decode(fields[8]);
                        item.TrafficSendRateBytesPerSecond = ParseNullableLong(fields[9]);
                        item.TrafficReceiveRateBytesPerSecond = ParseNullableLong(fields[10]);
                    }
                    else
                    {
                        item.DeviceType = Decode(fields[4]);
                        if (hasDurationFormat)
                            item.ConnectionDuration = Decode(fields[5]);
                    }

                    Items.Add(item);
                }
            }
            catch
            {
                // A corrupt or inaccessible history file must not prevent
                // NetWatch from opening or synchronizing with the router.
            }
        }

        private void Save()
        {
            try
            {
                string directory = Path.GetDirectoryName(_storagePath);
                if (!String.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                IEnumerable<string> lines = Items.Select(item => String.Join("\t", new[]
                {
                    Encode(item.DeviceName),
                    Encode(item.IpAddress),
                    Encode(item.MacAddress),
                    Encode(item.Connection),
                    Encode(item.PortType),
                    Encode(item.DevType),
                    Encode(item.DeviceType),
                    Encode(item.UserSpecifiedDeviceType),
                    Encode(item.ConnectionDuration),
                    item.TrafficSendRateBytesPerSecond.HasValue
                        ? item.TrafficSendRateBytesPerSecond.Value.ToString(CultureInfo.InvariantCulture) : String.Empty,
                    item.TrafficReceiveRateBytesPerSecond.HasValue
                        ? item.TrafficReceiveRateBytesPerSecond.Value.ToString(CultureInfo.InvariantCulture) : String.Empty,
                    item.LastSeen.ToBinary().ToString(CultureInfo.InvariantCulture)
                }));

                string temporaryPath = _storagePath + ".tmp";
                File.WriteAllLines(temporaryPath, lines, new UTF8Encoding(false));
                File.Copy(temporaryPath, _storagePath, true);
                File.Delete(temporaryPath);
            }
            catch
            {
                // History is a convenience feature. Storage failure must not
                // interrupt router synchronization or hide the live device list.
            }
        }

        private static string CreateKey(string macAddress, string ipAddress)
        {
            string mac = (macAddress ?? String.Empty).Trim()
                .Replace("-", String.Empty).Replace(":", String.Empty);
            if (mac.Length == 12 && mac.All(Uri.IsHexDigit))
                return "MAC:" + mac.ToUpperInvariant();

            string ip = (ipAddress ?? String.Empty).Trim();
            return String.IsNullOrWhiteSpace(ip) ? null : "IP:" + ip;
        }

        private static bool IsUseful(string value)
        {
            return !String.IsNullOrWhiteSpace(value) &&
                !String.Equals(value.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase) &&
                value.Trim() != "--";
        }

        private static string Encode(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? String.Empty));
        }

        private static string Decode(string value)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(value ?? String.Empty)); }
            catch { return String.Empty; }
        }

        private static long? ParseNullableLong(string value)
        {
            long parsed;
            if (String.IsNullOrWhiteSpace(value) ||
                !Int64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ||
                parsed < 0)
                return null;
            return parsed;
        }
    }
}
