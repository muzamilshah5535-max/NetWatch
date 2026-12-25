# NetWatch 0.5.9 — Huawei HG8145V5 login protocol correction

- Corrects the Huawei anti-replay token request to an unauthenticated GET /asp/GetRandCount.asp.
- Corrects the raw Cookie header value for /login.cgi to body=Language:english:id=-1.
- Sends one credential submission and stops if the router does not issue an authenticated session, reducing the risk of triggering temporary lockout.
- Continues checking Set-Cookie and Set-Cookie2 and rejects anonymous id=-1 sessions.
- Retrieves LAN devices through POST /html/bbsp/common/GetLanUserDevInfo.asp after authentication.
- Supports USERDevice and USERDeviceNew rows and uses router device aliases as a fallback when host names are blank.
- Retains Copy error details without exposing passwords, tokens, or session cookies.
- Router integration remains read-only.

## Verification status

GitHub Actions runs the Huawei parser/session fixtures, Windows WPF compilation, startup smoke test, installer build, and silent installation/uninstallation checks. These automated tests do not authenticate to the user's private router. Actual compatibility depends on the exact Huawei model, ISP firmware and valid web-management credentials.

Some Huawei ONTs temporarily lock the local web interface after repeated incorrect credentials. NetWatch does not try default passwords or repeat a failed login. HTTP is not encrypted; use it only on a trusted LAN.
