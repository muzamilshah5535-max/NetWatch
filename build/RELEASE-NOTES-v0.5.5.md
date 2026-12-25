# NetWatch 0.5.5 — Huawei router discovery preview

- Adds an optional, read-only Huawei HG8145V5 / GI2907V5 router connection profile.
- Reads the router's connected-device page and imports reported device name, IPv4 address, MAC address, connection port and device type when the firmware exposes the supported format.
- Merges router device names into the Devices tab and protects them from late PTR/NetBIOS lookup results.
- Keeps router credentials in memory only; they are not saved to settings or logs. Password input is cleared after successful connection.
- Implements no router configuration writes. NetWatch does not modify Wi-Fi, DHCP, DNS, filtering, firewall or reboot settings.
- Filters subnet network/broadcast addresses, limited broadcast, multicast/reserved IPv4 entries and all-ones broadcast MAC rows from ARP discovery.
- Adds a Router devices metric to Overview and parser regression tests for the Huawei response format and ARP special addresses.

## Verification status

The automated Windows CI build, parser fixtures, startup smoke test, and installer/uninstaller tests validate the packaged application. Actual login and device-list compatibility still needs verification against the target router and its ISP-customized firmware. Firmware variants may use a different login/session format. Some router panels use HTTP with Base64-obscured passwords; Base64 is not encryption, so use this only on a trusted home LAN. HTTPS is supported only when Windows trusts the router certificate.

The DNS listener remains opt-in and is not automatically configured on client devices. This release does not change router or client DNS/DHCP settings and does not implement bandwidth accounting.
