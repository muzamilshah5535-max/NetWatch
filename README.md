# NetWatch

Windows desktop network-visibility utility. The Windows build workflow compiles the WPF app, runs DNS/device-name/Huawei-router parser tests, smoke-tests application startup, creates a Windows installer and portable ZIP, and publishes both in a GitHub Release.

The 0.5.5 development preview adds an optional read-only Huawei HG8145V5/GI2907V5 connected-device integration. It can import device names, IP addresses, MAC addresses, connection ports and device types when the router firmware exposes the expected web-panel response. Exact firmware compatibility still requires a test against the actual router.

Router credentials are entered locally, held in memory only, and are not saved or sent to NetWatch servers. Some router firmware uses HTTP with Base64-obscured passwords; Base64 is not encryption. Use the feature only on a trusted home LAN. The integration does not change router Wi-Fi, DHCP, DNS, firewall, filtering or reboot settings.

NetWatch records DNS lookup metadata only when DNS requests are sent to its local listener. It does not inspect HTTPS page contents, messages, credentials, or full URLs. It does not measure per-device bandwidth. Use only on networks you own or are authorized to administer.
