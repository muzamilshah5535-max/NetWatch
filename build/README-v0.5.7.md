# NetWatch 0.5.7 — Huawei router authentication fix

NetWatch is a Windows desktop utility for local IPv4 device discovery and DNS-query metadata collection.

## Huawei router device discovery

This release improves the read-only Huawei HG8145V5 / GI2907V5 router integration.

The newer login flow now follows the captured Huawei request sequence more closely:

1. POST an empty request to /asp/GetRandCount.asp.
2. Reuse the same HttpClient keep-alive connection for POST /login.cgi.
3. Send the language-scoped pre-login cookie in the form Cookie=body:Language:english:id=-1.
4. Include the Language=english form field and browser-style Origin, Referer, Accept and X-Requested-With headers.
5. Preserve the complete session cookie issued by the router.
6. POST an empty form body to /html/bbsp/common/GetLanUserDevInfo.asp with the session cookie and the expected AJAX headers.

When compatible firmware exposes USERDevice rows, NetWatch imports the reported device name, IPv4 address, MAC address, connection port and device type. Router-reported names are merged into the Devices list and take precedence over PTR/NetBIOS guesses.

The older /login.asp flow remains as a fallback for firmware that still provides it.

## Copyable diagnostics

The Huawei Router tab now has a Copy error details button. It copies the router address, HTTP/HTTPS selection and the visible error/status text. It does not include the entered password or the router session cookie.

## Security and compatibility

The integration is read-only. It does not change Wi-Fi, DHCP, DNS, firewall, filtering, reboot or other router configuration.

Credentials stay in memory only and are not saved to settings, logs, the source repository or a NetWatch server. Some HG8145V5 firmware sends credentials over HTTP with Base64 encoding; Base64 is not encryption. Use HTTP only on a trusted home LAN. HTTPS requires a certificate trusted by Windows; NetWatch does not bypass certificate validation.

**Firmware compatibility is not guaranteed.** ISP-customized firmware may change the login challenge, accepted account privileges, session cookie or connected-device response. Automated fixture tests and Windows packaging tests cannot confirm the actual router login on a private LAN.

## Other features

- Removes subnet network/broadcast addresses, limited broadcast, multicast/reserved IPv4 entries and all-ones broadcast MAC rows from ARP discovery.
- Keeps router-reported names when background PTR/NetBIOS lookup completes.
- DNS monitoring remains separate: it records requests sent to this PC's listener and does not automatically redirect other devices to it.

Use NetWatch only on networks you own or are authorized to administer. Never share the router password in chat or paste it into diagnostics.
