# NetWatch 0.5.13 — accurate router-reported device status

NetWatch is a Windows desktop network visibility utility being developed toward an all-in-one IT and network operations workspace.

## What is new in 0.5.13

- Shows each device's actual Online / Offline status in the existing Huawei Router table.
- Reads the status from the router's per-device DevStatus value instead of assuming every row returned by the router is online.
- Displays router-reported connection duration and a local last-seen-online timestamp.
- Keeps devices absent from a later snapshot as Not listed rather than incorrectly calling them Offline.
- Uses Not reported for unfamiliar or empty status values rather than guessing.
- Removes the redundant separate Device Status tab. Device status and history are shown alongside each device in Huawei Router.

## Presence definitions

- **Online / Offline:** The explicit status supplied by the router for that device.
- **Not reported:** The router row did not contain a recognized status value.
- **Not listed:** A previously observed device was not included in the latest router response. This is not treated as proof that the device is offline.
- **Last seen:** The time NetWatch last observed the router reporting that device as Online. It is not the device's exact disconnect time.
- **Connection duration:** The duration supplied by the router, where available.

Stored devices display Not checked after NetWatch restarts until the next successful router synchronization. A failed synchronization does not update device status.

## Existing capabilities

- Local IPv4 device discovery with IP and MAC information.
- Best-effort hostname lookup using reverse DNS and Windows NetBIOS.
- Huawei HG8145V5 / GI2907V5 connected-device integration, where supported by firmware.
- Optional local DNS listener and DNS-query metadata history.
- Copyable router diagnostics that exclude passwords, login tokens and session cookies.

DNS history only includes requests sent to NetWatch's local DNS listener. Devices using another resolver, encrypted DNS, a VPN or cached answers may not appear. DNS names are not a complete browsing history. NetWatch does not decrypt HTTPS or collect page contents, messages, credentials or full URLs.

## Remaining roadmap

Per-device upload/download usage requires trustworthy per-client counters from the exact router firmware or another supported measurement source. Router CPU and memory measurements are not per-device bandwidth.

Device blocking is not enabled in this release. Router access-control changes require firmware-specific validation, fresh page tokens, read-after-write confirmation, an audit log and a safe recovery path before they should be exposed.

See PRODUCT-ROADMAP.md for the broader all-in-one IT direction.

## Security

The Huawei integration remains read-only in this release. Router credentials are held in application memory only and are not saved to disk or sent to NetWatch servers. Some firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use HTTP only on a trusted LAN. HTTPS is used only when selected and the router certificate validates normally.

Use NetWatch only on networks you own or are authorized to administer.
