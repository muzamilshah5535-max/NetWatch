# NetWatch 0.5.7 — Huawei router authentication fix

- Corrects the Huawei pre-login cookie to the language-scoped format used by compatible firmware.
- Gets the one-time token with an empty POST to /asp/GetRandCount.asp, then submits /login.cgi using the same persistent HTTP client and keep-alive connection.
- Adds browser-style request headers to the Huawei login sequence.
- Sends the connected-device page as an empty form POST with the router session cookie, Origin, Referer and X-Requested-With headers.
- Preserves the full session cookie returned by Huawei and accepts varying session ID lengths.
- Adds a Copy error details button. Copied diagnostics include router IP, transport and visible error text but exclude passwords and session cookies.
- Keeps router integration read-only and retains broadcast filtering from v0.5.5.

## Verification status

Automated token/cookie/parser tests, Windows compilation, startup smoke test, installer build and installer/uninstaller checks run in GitHub Actions. Actual login and device-list retrieval still need confirmation against the user's ISP-customized firmware because that router is only reachable on the user's private LAN.

HTTP router login is not encrypted; Base64-encoded passwords are not protected in transit. Use HTTP only on a trusted home network. Do not share the router password.
