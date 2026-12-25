# NetWatch 0.5.6 — Huawei login compatibility update

NetWatch is a Windows desktop utility for local IPv4 device discovery and DNS-query metadata collection.

## Huawei router device discovery

This release improves the optional, read-only connection profile for Huawei HG8145V5 / GI2907V5 web-panel firmware families.

The router client now supports two known Huawei authentication variants:

1. POST /asp/GetRandCount.asp with the initial language/session cookie, followed by POST /login.cgi.
2. The legacy GET /login.asp page-token flow, followed by POST /login.cgi.

After login, NetWatch retains the router's session cookie as returned by the router and tries documented Huawei cookie variants if the first authenticated device-list request is refused. It then requests:

/html/bbsp/common/GetLanUserDevInfo.asp

When the firmware exposes the supported USERDevice response format, NetWatch imports reported device name, IPv4 address, MAC address, connection port and device type. Router-reported names are merged into the Devices list and take precedence over best-effort PTR/NetBIOS names.

The router profile accepts a private IPv4 gateway, username and password. Credentials are held in application memory only, cleared from the password field after successful connection, and never written to settings, logs, the source repository or a NetWatch server. The client implements only login and connected-device retrieval; it does not change Wi-Fi, DHCP, DNS, firewall, filtering, reboot or other router settings.

## Better connection diagnostics

The Router tab now distinguishes failures at the login challenge, login submission, session-cookie and connected-device request stages. In particular, an HTTP 403 from /login.asp no longer prevents NetWatch from trying the alternate /asp/GetRandCount.asp challenge first.

**Firmware compatibility is not guaranteed.** Huawei ISP-customized firmware may change the login handshake, account permissions, session cookie or device-list response. The automated tests use representative fixtures and do not replace a test against the exact router firmware and account.

## Transport security

Some HG8145V5 firmware exposes its panel over HTTP and Base64-obscures the password. Base64 is not encryption. Use HTTP only on a trusted home LAN. HTTPS can be selected when the router provides it with a certificate trusted by Windows. NetWatch does not bypass TLS certificate validation. Do not use router administration over public Wi-Fi or another untrusted network.

## Device discovery cleanup

- Filters subnet network/broadcast addresses, limited broadcast, multicast/reserved IPv4 entries and all-ones broadcast MAC rows from ARP discovery.
- Shows a separate count of devices returned by the router.
- Keeps router-reported names when background PTR/NetBIOS lookup completes.

## DNS monitoring

The DNS listener is separate from router device discovery. It records requests sent to this PC's DNS listener and forwards them to the configured upstream DNS resolver. Other devices are not automatically redirected to this listener. Any DNS/DHCP changes remain the network administrator's decision and are not made by NetWatch.

DNS request history is metadata, not proof that a page loaded. NetWatch does not decrypt HTTPS or collect full URLs, page contents, credentials or messages. Devices using encrypted DNS, a VPN, cached DNS answers or another resolver may not appear in DNS history.

Use NetWatch only on networks you own or are authorized to administer. Router usernames and passwords should never be shared in chat or committed to source control.
