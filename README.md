# NetWatch

NetWatch is a Windows desktop network visibility utility being developed toward an all-in-one IT and network operations workspace.

## Current release

v0.5.14 corrects the Huawei USERDevice field mapping. It reads status from DevStatus (argument 6), connection medium from PortType (argument 7), connection time from Time (argument 8), and DeviceType from argument 12. Optional per-device send/receive byte counters are parsed when the router provides them.

The v0.5.13 release used incorrect positional indexes, which caused the router's DevType to appear as Not reported, PortType to appear as connection duration, and IPv6Enabled to appear as device type. v0.5.14 corrects these mappings and adds regression tests that use the actual Huawei field order.

## Current capabilities

- Local IPv4 device discovery with IP and MAC information.
- Device-name lookup using reverse DNS and Windows NetBIOS.
- Huawei HG8145V5 / GI2907V5 connected-device synchronization where supported by firmware.
- Router-reported per-device Online/Offline status in the Huawei Router table.
- Router-reported connection type and duration.
- Local last-seen-online history.
- Optional per-device traffic byte counters when the router response supplies them.
- Optional local DNS listener and DNS-query metadata.
- Copyable router diagnostics that exclude passwords and session cookies.

## Status and traffic interpretation

Online/Offline comes from the router's DevStatus field. Not reported means the response has no recognized status. Not listed means a previously seen device was omitted from the latest router response, which is not treated as proof it is offline. Last seen records when NetWatch last received an Online status from the router.

Per-device download/upload rates are shown only when the router supplies the corresponding USERDevice traffic counters; they are not estimated from IP/MAC discovery. DNS metadata only includes requests sent to NetWatch's local DNS listener. Devices using another resolver, encrypted DNS, a VPN or cached answers may not appear. DNS names are not a complete browsing history. NetWatch does not decrypt HTTPS or collect page contents, messages, credentials or full URLs.

## Product roadmap

See PRODUCT-ROADMAP.md for the all-in-one IT direction, including domain activity, network health, device management, reporting and further bandwidth telemetry.

Device blocking requires exact-firmware access-control validation and read-after-write verification before it can be enabled.

## Security

Router credentials are entered locally and held in memory only; they are not saved to settings or sent to NetWatch servers. Some Huawei firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use HTTP only on a trusted LAN. HTTPS is used only when selected and the certificate validates normally.

Use NetWatch only on networks you own or are authorized to administer.
