# NetWatch 0.5.10 — persistent Huawei login connection

This release fixes a missing transport requirement in prior Huawei router integrations.

## What was wrong

Earlier builds requested the one-time anti-replay token and submitted /login.cgi as separate HttpClient requests. Although keep-alive was requested, HttpClient connection pooling did not guarantee that both requests used the same underlying TCP socket. Some Huawei ONT firmware binds the token to the exact socket that requested it and returns HTTP 200 without an authenticated session when the login request arrives on a different connection.

## What changed

- Uses a dedicated HTTP/1.1 TCP connection for the login bootstrap.
- Requests the token with GET /asp/GetRandCount.asp; if the endpoint does not return a token, tries POST on the same socket.
- Submits exactly one credential request to /login.cgi on that same socket.
- Sends the pre-login cookie and browser-style headers.
- Parses Set-Cookie and Set-Cookie2 directly from the raw response.
- Reports response status and header names without exposing cookies, tokens or passwords.
- Keeps the subsequent connected-device request separate, using the authenticated session cookie.
- Adds an automated local TCP-server regression test proving both bootstrap requests use the same socket.

The connector remains read-only and does not change router configuration.

## Important compatibility note

Huawei firmware differs by model, ISP branding and configuration mode. The persistent-socket requirement fixes one documented class of silent login rejection. The automated loopback test proves the client uses one socket; it cannot prove the user's private router accepts the selected cookie dialect or account privileges.

Use the same web-management account that succeeds in the router's browser login. Do not repeatedly retry rejected credentials: some Huawei firmware temporarily locks the management login. Credentials and session cookies are never copied into diagnostics.

## Transport security

HTTP router management is not encrypted. Use it only on a trusted local network. HTTPS is used only when selected and the certificate validates normally. NetWatch does not bypass TLS certificate validation.
