# NetWatch 0.5.9 — Huawei HG8145V5 login protocol correction

NetWatch is a Windows desktop utility for local IPv4 device discovery and DNS-query metadata collection.

## Huawei router authentication profile

This release corrects two request details in the HG8145V5 / EG8145V5-style login profile, based on published Huawei ONT client implementations:

1. Fetch the anti-replay token with an unauthenticated GET to /asp/GetRandCount.asp.
2. Submit one POST to /login.cgi with UserName, Base64-encoded PassWord, Language=english, x.X_HW_Token, and the exact raw Cookie header value body=Language:english:id=-1.

Previous NetWatch builds sent the token request as POST and used an incorrect cookie value. The new profile does not submit repeated credential attempts if login.cgi fails to issue an authenticated session. It validates the session account id and rejects id=-1 anonymous sessions.

After authentication, NetWatch uses the router session cookie to POST /html/bbsp/common/GetLanUserDevInfo.asp. When the firmware returns USERDevice or USERDeviceNew rows, the app imports device names, IP addresses, MAC addresses, ports, and device-type fields. If the host name is blank, a router-assigned alias is used as a fallback.

The older /login.asp profile is used only if the unauthenticated token endpoint itself is unavailable. NetWatch does not bypass router authentication.

## Credentials and compatibility

The username and password must be valid web-management credentials for this exact ONT and account. Wi-Fi credentials may be different. ISP-customized firmware may replace Huawei factory accounts, disable local management, or restrict device-list visibility. If the same account cannot log into the router's own browser page, NetWatch cannot create an authenticated router session either; the account must be confirmed or re-enabled by the network/ISP administrator.

Huawei documentation notes that repeated incorrect login attempts can temporarily lock the web interface. NetWatch therefore does not cycle through default passwords or repeatedly retry credentials.

## Diagnostics

The Huawei Router tab includes a Copy error details button. It copies the router address, HTTP/HTTPS selection and visible status text, but never the password, login token, or session cookie.

## Security

Router integration is read-only: no Wi-Fi, DHCP, DNS, firewall, access-control, reboot, or other router configuration is changed. Credentials remain in memory only.

Some ONT firmware uses HTTP with a Base64-encoded password. Base64 is not encryption. Use HTTP only on a trusted home LAN. HTTPS requires a certificate trusted by Windows; NetWatch does not bypass certificate validation.

Use NetWatch only on networks you own or are authorized to administer. Never share router passwords in chat or diagnostic text.

## DNS monitoring

DNS collection is separate from router discovery. It records DNS requests sent to this PC's listener and does not automatically redirect other devices to that listener.
