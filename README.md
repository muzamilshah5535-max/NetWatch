# NetWatch

NetWatch is a Windows desktop network visibility utility being developed toward an all-in-one IT and network operations workspace.

## Current release baseline

The known-good baseline is v0.5.10. The v0.5.12 development branch adds a Device Status view based on successful Huawei connected-device snapshots and a local last-seen history. The Windows workflow builds a WPF application, runs parser and regression tests, smoke-tests startup, creates an installer and portable ZIP, and tests installation/uninstallation.

## Current capabilities

- Discover local IPv4 devices and show IP and MAC addresses.
- Resolve device names using reverse DNS, Windows NetBIOS and router-provided aliases.
- Optionally read connected-device details from compatible Huawei HG8145V5 / GI2907V5 web-panel firmware.
- Show router-reported device presence and retain local last-seen history.
- Run an optional local DNS listener and retain DNS-query metadata sent to that listener.
- Copy router diagnostics without copying credentials, login tokens or session cookies.

## Presence status

Online means the device appears in the latest successful router connected-device snapshot. Offline means a previously observed device is absent from that snapshot. After restarting NetWatch, saved devices are shown as Not checked until a new successful router refresh. This is router-reported presence, not an ICMP ping.

## Planned all-in-one IT capabilities

See [PRODUCT-ROADMAP.md](PRODUCT-ROADMAP.md) for the feature plan and technical dependencies.

Per-device bandwidth requires trustworthy per-client counters from the router or another supported source. Device blocking requires firmware-specific access-control support and must be verified against the exact ISP-customized router before write operations are enabled.

## Security and privacy

Router credentials are entered locally and held in memory only; they are not saved to settings or sent to NetWatch servers. Some Huawei firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use HTTP only on a trusted LAN. HTTPS is used only when selected and the certificate validates normally.

DNS metadata is available only for requests sent to Netwatch's local DNS listener. Devices using another resolver, encrypted DNS, a VPN or cached answers may not appear. DNS names are not a complete browsing history. NetWatch does not decrypt HTTPS or collect page contents, messages, credentials or full URLs.

Use NetWatch only on networks you own or are authorized to administer.
