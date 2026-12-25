# NetWatch 0.5.8 — HG8145V5 router login correction

- Aligns the HG8145V5 login flow with the published HG8145V5 implementation: POST /asp/GetRandCount.asp with the pre-login cookie Cookie=body:english:id=-1, followed by /login.cgi using the same cookie and Language=english.
- Reads session data from both Set-Cookie and Set-Cookie2 response headers.
- Parses the Huawei session account identifier and rejects anonymous id=-1 sessions.
- Does not submit a second credential attempt when login.cgi has already failed to issue an authenticated session, helping avoid lockout from repeated attempts.
- Retains the legacy /login.asp flow only when the public token endpoint itself is unavailable.
- Supports USERDeviceNew records and uses router-assigned device aliases when hostnames are blank.
- Retains the Copy error details button without copying credentials or session data.
- Router integration remains read-only.

## Verification status

GitHub Actions runs the Huawei parser/session tests, Windows WPF compilation, startup smoke test, installer build and silent install/uninstall validation. The target router is only reachable on the user's private LAN, so actual router login and connected-device retrieval cannot be asserted by cloud CI.

Some router variants use HTTP with Base64-encoded passwords; Base64 is not encryption. Use HTTP only on a trusted home network. Do not share router credentials.
