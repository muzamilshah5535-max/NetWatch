# NetWatch 0.5.14 — correct Huawei device status fields

NetWatch is a Windows desktop network visibility utility being developed toward an all-in-one IT and network operations workspace.

## What is new in 0.5.14

- Corrects the Huawei USERDevice positional mapping.
- Reads device status from argument 6 (DevStatus), not argument 5 (DevType).
- Reads connection medium from argument 7 (PortType: WIFI / ETH).
- Reads connection duration from argument 8 (Time).
- Reads DeviceType from argument 12, rather than displaying the IPv6Enabled flag as a device type.
- Retains DevType, UserSpecifiedDeviceType and LeaseTimeRemaining separately.
- Reads optional TrafficSendRate / TrafficRecvRate byte-per-second counters from USERDevice records when the firmware provides them.
- Supports RealMacAddr as a fallback for USERDeviceNew records.
- Keeps the status and history columns in the existing Huawei Router table.

## Huawei USERDevice field mapping

The parser follows the positional schema used by independent Huawei ONT implementations:

| Argument | Field |
|---:|---|
| 0 | Domain |
| 1 | IpAddr |
| 2 | MacAddr |
| 3 | Port |
| 4 | IpType |
| 5 | DevType |
| 6 | DevStatus |
| 7 | PortType |
| 8 | Time |
| 9 | HostName |
| 10 | IPv4Enabled |
| 11 | IPv6Enabled |
| 12 | DeviceType |
| 13 | UserDevAlias |
| 14 | UserSpecifiedDeviceType |
| 15 | LeaseTimeRemaining |
| 16 / 17 | TrafficSendRate / TrafficRecvRate on USERDevice |

USERDeviceNew uses RealMacAddr at argument 16 instead of traffic counters.

## Status and rate interpretation

- **Online / Offline:** Read from the router's DevStatus value. ACTIVE is also treated as Online, and INACTIVE as Offline.
- **Not reported:** The router status value is absent or not recognized. NetWatch does not infer status from unrelated 1 / 0 flags.
- **Not listed:** A previously observed device was omitted from the latest router response. This is not treated as proof that it is Offline.
- **Last seen:** Local time when NetWatch last received an Online status from the router. This is not an exact disconnect time.
- **Connection duration:** The router's Time field, where provided.
- **Download / Upload:** Optional router counters are shown in bytes per second when the USERDevice response includes non-zero rates. They are not calculated from IP/MAC discovery.

## Existing capabilities

- Local IPv4 device discovery with IP and MAC information.
- Best-effort hostname lookup using reverse DNS and Windows NetBIOS.
- Huawei HG8145V5 / GI2907V5 connected-device integration, where supported by firmware.
- Router-reported per-device status, connection type and duration.
- Local last-seen-online history.
- Optional local DNS listener and DNS-query metadata history.
- Copyable router diagnostics that exclude passwords, login tokens and session cookies.

DNS history only includes requests sent to NetWatch's local DNS listener. Devices using another resolver, encrypted DNS, a VPN or cached answers may not appear. DNS names are not a complete browsing history. NetWatch does not decrypt HTTPS or collect page contents, messages, credentials or full URLs.

## Remaining roadmap

Per-device rates depend on the counters exposed by the exact firmware. If the router omits them or returns zero, NetWatch displays no rate rather than estimating per-device traffic.

Device blocking is not enabled in this release. Router access-control changes require firmware-specific validation, fresh page tokens, read-after-write confirmation, an audit log and a safe recovery path before they should be exposed.

See PRODUCT-ROADMAP.md for the broader all-in-one IT direction.

## Security

The Huawei integration remains read-only in this release. Router credentials are held in application memory only and are not saved to disk or sent to NetWatch servers. Some firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use HTTP only on a trusted LAN. HTTPS is used only when selected and the router certificate validates normally.

Use NetWatch only on networks you own or are authorized to administer.
