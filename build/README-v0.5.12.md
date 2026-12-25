# NetWatch 0.5.12 — device presence and last-seen history

NetWatch is a Windows desktop network visibility utility for networks you own or are authorized to administer.

## What is new

- Adds a Device Status view.
- Uses the connected-device list from the latest successful Huawei router synchronization to mark previously observed devices Online or Offline.
- Displays device name, IP address, MAC address, connection port, and last-seen time.
- Retains the device inventory and last-seen timestamps locally under the current Windows user's LocalAppData folder.
- After restarting NetWatch, previously stored devices are shown as Not checked until a successful router refresh. This avoids presenting stale state as live status.
- A failed router request never changes the previously recorded presence state.

## How presence is determined

Presence is based on the router's connected-device snapshot, not an ICMP ping. A device is Online when it appears in the latest successful snapshot. A previously observed device is Offline when it is absent from a later successful snapshot. Firmware behavior can vary, so this is a router-reported status rather than a guarantee that the device is powered off.

The history file contains device names, IP addresses, MAC addresses, connection labels, device types, and last-seen timestamps. It does not contain router passwords, session cookies, login tokens, DNS queries, or website activity.

## Existing capabilities

- Local IPv4 device discovery using ARP information.
- Best-effort hostname lookup using reverse DNS and Windows NetBIOS.
- Optional local DNS listener and DNS-query metadata history.
- Read-only Huawei HG8145V5 / GI2907V5 connected-device integration, where supported by firmware.
- Copyable router diagnostics that exclude passwords and session cookies.

DNS history only includes requests sent to NetWatch's local DNS listener. Devices using another resolver, encrypted DNS, a VPN, or cached answers may not appear. DNS names are not a complete browsing history, and NetWatch does not decrypt HTTPS or collect page contents, messages, or credentials.

## Current limitations / next development stages

Per-device upload/download usage requires trustworthy router counters or another supported measurement source; IP/MAC discovery alone cannot provide it. The current Huawei integration does not claim per-device bandwidth measurements.

Device blocking is not included in this release. Some HG8145V5/GI2907V5 firmware exposes MAC-filter controls, but write operations are firmware-specific. They require fresh router page tokens and read-after-write verification. The correct behavior must be confirmed against the actual ISP-customized router before enabling destructive network controls.

## Security

The Huawei integration remains read-only in this release. Router credentials are held in memory only and are not saved to disk or sent to NetWatch servers. Some firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use HTTP only on a trusted LAN. HTTPS is used only when selected and the router certificate validates normally.

Use NetWatch only on networks you own or are authorized to administer.
