# NetWatch 0.5.8 — HG8145V5 router login correction

NetWatch is a Windows desktop utility for local IPv4 device discovery and DNS-query metadata collection.

## Huawei HG8145V5 connection

This update aligns the router login flow with a published implementation tested on an HG8145V5-family firmware:

1. POST an empty form to /asp/GetRandCount.asp with the HG8145V5 pre-login cookie.
2. Use the same cookie format for POST /login.cgi, with UserName, Base64-encoded PassWord, Language=english and x.X_HW_Token.
3. Read the authenticated session from Set-Cookie or Set-Cookie2.
4. Check the session account identifier. An id=-1 anonymous session is not treated as a successful login.
5. POST /html/bbsp/common/GetLanUserDevInfo.asp using the returned session cookie.

The previous NetWatch release used a different pre-login cookie string and omitted the cookie from the token request. That differed from the HG8145V5-specific reference implementation.

If the token endpoint itself is unavailable, the old /login.asp token flow remains as a fallback. NetWatch does not submit a second credential attempt if login.cgi has already returned without an authenticated session, to reduce the risk of temporary account lockout.

## Device names

The parser supports USERDevice and USERDeviceNew records. When a host name is absent, it uses the router-assigned user alias if that field is provided. Names, IP addresses, MAC addresses, connection ports and device types are imported when the firmware returns those fields.

## Copyable error details

The Huawei Router tab includes a Copy error details button. It copies the router address, HTTP/HTTPS selection and visible error/status message. It never includes the password, login token or session cookie.

## Security and compatibility

The router integration is read-only. It does not change Wi-Fi, DHCP, DNS, firewall, filtering, access-control, reboot or other router configuration.

Credentials stay in application memory only and are not saved to settings, logs, the repository or a NetWatch server. Some HG8145V5 firmware uses HTTP with a Base64-encoded password; Base64 is not encryption. Use HTTP only on a trusted home LAN. HTTPS requires a certificate trusted by Windows; NetWatch does not bypass certificate validation.

Firmware and ISP customizations differ. Automated tests validate parsing, login-cookie handling and Windows packaging, but cannot prove compatibility with a particular router on a private LAN. The account entered must be the router's own web-management account with permission to view connected devices; a Wi-Fi password is not sufficient.

Do not repeatedly submit credentials after a login failure. Some Huawei firmware temporarily locks an account after repeated failed attempts.

## DNS monitoring

DNS collection is separate from router discovery. It records requests sent to this PC's DNS listener. It does not automatically redirect other devices to that listener. DNS collection can remain stopped while testing router synchronization.

Use NetWatch only on networks you own or are authorized to administer. Never share router passwords or paste them into diagnostics.
