using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NetWatch.Tests
{
    internal static class NetworkAnalyticsTests
    {
        private static int _passed;
        private static int _failed;

        private static void Check(string name, bool condition)
        {
            if (condition) _passed++;
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name);
            }
        }

        public static int Main(string[] args)
        {
            string path = Path.Combine(Path.GetTempPath(),
                "NetWatch-Traffic-" + Guid.NewGuid().ToString("N") + ".csv");

            try
            {
                DateTime now = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Local);
                var events = new[]
                {
                    new DomainEvent { Timestamp = now.AddMinutes(-10), DeviceIp = "192.168.100.11", Domain = "example.com", RecordType = "A" },
                    new DomainEvent { Timestamp = now.AddMinutes(-9), DeviceIp = "192.168.100.11", Domain = "example.com", RecordType = "AAAA" },
                    new DomainEvent { Timestamp = now.AddMinutes(-8), DeviceIp = "192.168.100.12", Domain = "example.net", RecordType = "A" },
                    new DomainEvent { Timestamp = now.AddDays(-2), DeviceIp = "192.168.100.11", Domain = "old.example.org", RecordType = "A" }
                };

                var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "192.168.100.11", "OFFICE-PC" },
                    { "192.168.100.12", "PHONE" }
                };

                List<DomainSummaryRecord> summaries = NetworkAnalytics.SummarizeDomains(events, names);
                Check("domain summary groups the same device and domain", summaries.Count == 3 &&
                    summaries.Any(x => x.DeviceIp == "192.168.100.11" &&
                        x.Domain == "example.com" && x.RequestCount == 2));
                Check("domain summary resolves device names", summaries.Any(x =>
                    x.DeviceName == "OFFICE-PC" && x.Domain == "example.com"));

                List<DomainEvent> filtered = NetworkAnalytics.FilterDomainEvents(
                    events, "192.168.100.11", "EXAMPLE", now.AddDays(-1));
                Check("domain filter applies device, case-insensitive search and time range",
                    filtered.Count == 2 && filtered.All(x => x.DeviceIp == "192.168.100.11"));
                Check("domain filter sorts most recent first",
                    filtered.Count == 2 && filtered[0].Timestamp >= filtered[1].Timestamp);

                var identityEvents = new[]
                {
                    new DomainEvent { Timestamp = now.AddMinutes(-3), DeviceIp = "192.168.100.11", DeviceMac = "aa:bb:cc:dd:ee:11", DeviceName = "WORKSTATION", Domain = "same.example", RecordType = "A" },
                    new DomainEvent { Timestamp = now.AddMinutes(-2), DeviceIp = "192.168.100.21", DeviceMac = "aa:bb:cc:dd:ee:11", DeviceName = "WORKSTATION", Domain = "same.example", RecordType = "AAAA" },
                    new DomainEvent { Timestamp = now.AddMinutes(-1), DeviceIp = "192.168.100.22", DeviceMac = "aa:bb:cc:dd:ee:22", DeviceName = "WORKSTATION", Domain = "same.example", RecordType = "A" }
                };
                List<DomainSummaryRecord> identitySummaries =
                    NetworkAnalytics.SummarizeDomains(identityEvents, names);
                Check("domain summaries follow MAC identity across DHCP IP changes",
                    identitySummaries.Count == 2 &&
                    identitySummaries.Any(x => x.DeviceMac == "aa:bb:cc:dd:ee:11" &&
                        x.RequestCount == 2 && x.DeviceIp == "192.168.100.21"));
                Check("same hostname on different MAC addresses remains separate",
                    identitySummaries.Count == 2 &&
                    identitySummaries.Select(x => x.DeviceMac).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 2);
                List<DomainEvent> byMac = NetworkAnalytics.FilterDomainEvents(
                    identityEvents, "MAC:AABBCCDDEE11", "same.example", null);
                Check("device filter follows MAC identity across DHCP IP changes",
                    byMac.Count == 2 && byMac.All(x => x.DeviceMac == "aa:bb:cc:dd:ee:11"));

                string domainPath = Path.Combine(Path.GetTempPath(),
                    "NetWatch-Domains-" + Guid.NewGuid().ToString("N") + ".csv");
                try
                {
                    var domainStore = new DomainEventStore(domainPath);
                    var eventWithIdentity = new DomainEvent
                    {
                        Timestamp = now,
                        DeviceIp = "192.168.100.31",
                        DeviceMac = "aa:bb:cc:dd:ee:31",
                        DeviceName = "DNS-CLIENT",
                        Domain = "persist.example",
                        RecordType = "A"
                    };
                    domainStore.Append(eventWithIdentity);
                    List<DomainEvent> reloadedEvents = domainStore.LoadRecent(10);
                    Check("DNS store persists event-time MAC and device name",
                        reloadedEvents.Count == 1 &&
                        reloadedEvents[0].DeviceMac == eventWithIdentity.DeviceMac &&
                        reloadedEvents[0].DeviceName == eventWithIdentity.DeviceName);

                    File.WriteAllLines(domainPath, new[]
                    {
                        "timestamp,device_ip,domain,record_type",
                        "\"" + now.ToString("o", System.Globalization.CultureInfo.InvariantCulture) + "\",\"192.168.100.32\",\"legacy.example\",\"AAAA\""
                    }, new System.Text.UTF8Encoding(false));
                    List<DomainEvent> legacyEvents = domainStore.LoadRecent(10);
                    Check("DNS store reads existing four-column history",
                        legacyEvents.Count == 1 && legacyEvents[0].Domain == "legacy.example" &&
                        String.IsNullOrEmpty(legacyEvents[0].DeviceMac));
                    domainStore.Append(eventWithIdentity);
                    string upgradedHeader = File.ReadAllLines(domainPath)[0];
                    List<DomainEvent> afterUpgrade = domainStore.LoadRecent(10);
                    Check("DNS store upgrades the CSV header without discarding legacy records",
                        upgradedHeader == "timestamp,device_ip,domain,record_type,device_mac,device_name" &&
                        afterUpgrade.Count == 2 && afterUpgrade.Any(x => x.Domain == "legacy.example"));
                }
                finally
                {
                    try { if (File.Exists(domainPath)) File.Delete(domainPath); } catch { }
                    try { if (File.Exists(domainPath + ".tmp")) File.Delete(domainPath + ".tmp"); } catch { }
                }

                var store = new TrafficHistoryStore(path);
                var devices = new[]
                {
                    new HuaweiRouterDevice
                    {
                        Host = "OFFICE-PC",
                        IpAddress = "192.168.100.11",
                        MacAddress = "9c:fc:e8:4b:1f:6d",
                        TrafficReceiveRateBytesPerSecond = 2048000,
                        TrafficSendRateBytesPerSecond = 512000
                    },
                    new HuaweiRouterDevice
                    {
                        Host = "PHONE",
                        IpAddress = "192.168.100.12",
                        MacAddress = "d8:bb:c1:0e:46:09"
                    }
                };
                Check("traffic store appends only devices with router counters",
                    store.AppendSnapshot(devices, now) == 1);

                List<DeviceTrafficSample> loaded = store.LoadRecent(20);
                Check("traffic samples persist and reload", loaded.Count == 1 &&
                    loaded[0].DeviceName == "OFFICE-PC" &&
                    loaded[0].DownloadBytesPerSecond == 2048000 &&
                    loaded[0].UploadBytesPerSecond == 512000);
                Check("traffic display formats byte rates", loaded.Count == 1 &&
                    loaded[0].DownloadRateText.Contains("MB/s") &&
                    loaded[0].UploadRateText.Contains("KB/s"));
                Check("partial rate counters do not create an invented zero direction",
                    store.AppendSnapshot(new[]
                    {
                        new HuaweiRouterDevice
                        {
                            Host = "PARTIAL",
                            IpAddress = "192.168.100.14",
                            MacAddress = "aa:bb:cc:dd:ee:14",
                            TrafficReceiveRateBytesPerSecond = 1024
                        }
                    }, now.AddSeconds(20)) == 0);

                Check("missing rate counters do not create fake zero samples",
                    store.AppendSnapshot(new[]
                    {
                        new HuaweiRouterDevice
                        {
                            Host = "UNKNOWN",
                            IpAddress = "192.168.100.13",
                            MacAddress = "aa:bb:cc:dd:ee:13"
                        }
                    }, now.AddSeconds(30)) == 0);

                Console.WriteLine("Network analytics tests: " + _passed + " passed, " + _failed + " failed.");
                return _failed == 0 ? 0 : 1;
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
            }
        }
    }
}