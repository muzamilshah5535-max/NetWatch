using System;
using System.Collections.Generic;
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
                    DeviceType = "Computer"
                };
                var phone = new HuaweiRouterDevice
                {
                    Host = "PHONE",
                    IpAddress = "192.168.100.23",
                    MacAddress = "aa:bb:cc:dd:ee:23",
                    Port = "SSID1",
                    DeviceType = "Mobile"
                };

                tracker.Apply(new[] { desktop, phone });
                Check(tracker.Items.Count == 2, "adds devices from a successful router snapshot");
                Check(tracker.OnlineCount == 2 && tracker.OfflineCount == 0,
                    "marks all devices in the router snapshot online");

                DevicePresenceRecord desktopRecord = tracker.Items.First(x => x.MacAddress == desktop.MacAddress);
                DateTime lastSeen = desktopRecord.LastSeen;
                Check(desktopRecord.DeviceName == "OFFICE-PC" &&
                    desktopRecord.IpAddress == "192.168.100.22" &&
                    desktopRecord.Connection == "LAN1",
                    "retains router-reported name, IP and connection type");

                tracker.Apply(new[] { phone });
                Check(desktopRecord.Status == "Offline",
                    "marks a previously seen device offline when absent from a successful snapshot");
                Check(desktopRecord.LastSeen == lastSeen,
                    "preserves the last-seen time when a device becomes offline");
                Check(tracker.OnlineCount == 1 && tracker.OfflineCount == 1,
                    "recounts online and offline devices");

                var reloaded = new DevicePresenceTracker(path);
                DevicePresenceRecord reloadedDesktop = reloaded.Items.First(x => x.MacAddress == desktop.MacAddress);
                Check(reloaded.Items.Count == 2, "persists the device inventory locally");
                Check(reloadedDesktop.LastSeen == lastSeen,
                    "persists the last-seen timestamp");
                Check(reloadedDesktop.Status == "Not checked",
                    "does not assume a device is still online after NetWatch restarts");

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