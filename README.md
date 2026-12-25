# NetWatch

NetWatch is a Windows desktop network visibility utility being developed toward an all-in-one IT and network operations workspace.

## Current release

v0.5.13 adds per-device Online/Offline status to the existing Huawei Router table. Status is read from the router's explicit device-status field. It also shows router-reported connection duration and local last-seen-online time. It does not infer Offline merely because a row is absent from a response.

The previous known-good router synchronization was confirmed by the user on v0.5.10. The v0.5.13 workflow preserves the persistent Huawei login implementation and runs parser, presence-history, app startup, installer, and uninstaller tests.

## Current capabilities

- Local IPv4 device discovery with IP and MAC information.
- Device-name lookup using reverse DNS and Windows NetBIOS.
- Huawei HG8145V5 / GI2907V5 connected-device synchronization where supported by firmware.
- Router-reported per-device status in the Huawei Router table.
- Local last-seen-online history and router-reported connection duration.
- Optional local DNS listener and DNS-query metadata.
- Copyable router diagnostics that exclude passwords and session cookies.

## Status interpretation

Online/Offline comes from the router's own DevStatus value. Not reported means the response has no recognized status. Not listed means a previously seen device was omitted from the latest router response, which is not treated as proof it is offline. Last seen records when NetWatch last received an Online status from the router.

DNS metadata only includes requests sent to NetWatch's local DNS listener. Devices using another resolver, encrypted DNS, a VPN or cached answers may not appear. DNS names are not a complete browsing history. NetWatch does not decrypt HTTPS or collect page contents, messages, credentials or full URLs.

## Product roadmap

See PRODUCT-ROADMAP.md for the all-in-one IT direction, including domain activity, network health, bandwidth measurements, device management and reporting.

Per-device bandwidth requires trustworthy per-client counters. Device blocking requires exact-firmware access-control validation and read-after-write verification before it can be enabled.

## Security

Router credentials are entered locally and held in memory only; they are not saved to settings or sent to NetWatch servers. Some Huawei firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use HTTP only on a trusted LAN. HTTPS is used only when selected and the certificate validates normally.

Use NetWatch only on networks you own or are authorized to administer.
