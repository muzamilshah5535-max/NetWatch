using System;
using System.IO;
using System.Linq;

namespace NetWatch.Tests
{
    internal static class DevicePresenceTrackerTests
    {
        private static int _passed;
        private static int _failed;

        private static void Check(bool condition, string name)
        {
            if (condition) _passed++;
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name);
            }
        }

        private static void Main()
        {
            string path = Path.Combine(Path.GetTempPath(),
                "NetWatch-Presence-" + Guid.NewGuid().ToString("N") + ".tsv");

            try
            {
                var tracker = new DevicePresenceTracker(path);
                var desktop = new HuaweiRouterDevice
                {
                    Host = "OFFICE-PC",
                    IpAddress = "192.168.100.22",
                    MacAddress = "aa:bb:cc:dd:ee:22",
                    Port = "LAN1",
                    Status = "Online",
                    ConnectionDuration = "0 hour 31 minute",
                    DeviceType = "Computer"
                };
                var phone = new HuaweiRouterDevice
                {
                    Host = "PHONE",
                    IpAddress = "192.168.100.23",
                    MacAddress = "aa:bb:cc:dd:ee:23",
                    Port = "SSID1",
                    Status = "Offline",
                    DeviceType = "Mobile"
                };

                tracker.Apply(new[] { desktop, phone });
                Check(tracker.Items.Count == 2, "adds devices from a successful router snapshot");
                Check(tracker.OnlineCount == 1 && tracker.OfflineCount == 1,
                    "uses the router's explicit online/offline state instead of marking every row online");

                DevicePresenceRecord desktopRecord = tracker.Items.First(x => x.MacAddress == desktop.MacAddress);
                DevicePresenceRecord phoneRecord = tracker.Items.First(x => x.MacAddress == phone.MacAddress);
                DateTime lastSeen = desktopRecord.LastSeen;
                Check(desktopRecord.DeviceName == "OFFICE-PC" &&
                    desktopRecord.IpAddress == "192.168.100.22" &&
                    desktopRecord.Connection == "LAN1" &&
                    desktopRecord.ConnectionDuration == "0 hour 31 minute",
                    "retains router-reported name, IP, connection and duration");
                Check(phoneRecord.Status == "Offline" && phoneRecord.LastSeen == DateTime.MinValue,
                    "keeps an offline device offline without inventing a last-seen time");

                desktop.Status = "Offline";
                tracker.Apply(new[] { desktop });
                Check(desktopRecord.Status == "Offline",
                    "updates status from the router when a previously online device goes offline");
                Check(desktopRecord.LastSeen == lastSeen,
                    "preserves the last online observation time after the router reports offline");
                Check(phoneRecord.Status == "Not listed",
                    "does not mistake a device missing from the latest router list for offline");
                Check(tracker.OnlineCount == 0 && tracker.OfflineCount == 1 && tracker.OtherCount == 1,
                    "counts only explicit router online/offline states");

                var reloaded = new DevicePresenceTracker(path);
                DevicePresenceRecord reloadedDesktop = reloaded.Items.First(x => x.MacAddress == desktop.MacAddress);
                Check(reloaded.Items.Count == 2, "persists the device inventory locally");
                Check(reloadedDesktop.LastSeen == lastSeen,
                    "persists the last-seen timestamp");
                Check(reloadedDesktop.Status == "Not checked",
                    "does not assume the previous router status is still current after restart");
                Check(reloadedDesktop.ConnectionDuration == "0 hour 31 minute",
                    "persists connection duration for display after restart");

                Console.WriteLine("Device presence tests: " + _passed + " passed, " + _failed + " failed.");
                Environment.ExitCode = _failed == 0 ? 0 : 1;
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
            }
        }
    }
}