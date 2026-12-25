# NetWatch 0.5.6 — Huawei login compatibility update

- Adds support for the Huawei POST /asp/GetRandCount.asp login challenge in addition to the legacy GET /login.asp token flow.
- Sends the expected initial language cookie and Language=english form field for the newer login variant.
- Preserves the router's returned session cookie and tries known Huawei session-cookie forms when requesting the connected-device list.
- Improves diagnostics to identify whether failure occurred while fetching the token, submitting login, accepting the session or reading connected devices.
- Keeps the integration read-only: no Wi-Fi, DHCP, DNS, filtering, firewall, reboot or other router settings are changed.
- Retains broadcast filtering and router-name merging from 0.5.5.

## Verification status

Automated parser tests, token/cookie regression tests, Windows compilation, startup smoke test and installer/uninstaller tests are run by GitHub Actions. Actual authentication and connected-device retrieval still need to be confirmed on the target router and its ISP-customized firmware.

Some HG8145V5 firmware sends credentials over HTTP with Base64 encoding; Base64 is not encryption. Use HTTP only on a trusted home LAN. HTTPS requires a certificate trusted by Windows; NetWatch does not bypass certificate validation.
