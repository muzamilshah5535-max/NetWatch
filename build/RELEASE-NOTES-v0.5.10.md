# NetWatch 0.5.10 — persistent Huawei login connection

- Replaces the two-request HttpClient login bootstrap with one explicit persistent HTTP/1.1 socket.
- Keeps GetRandCount.asp and login.cgi on the same TCP/TLS stream, matching Huawei firmware variants that bind the anti-replay token to the issuing socket.
- Supports GET token retrieval and POST fallback on that same connection, without submitting credentials during token detection.
- Submits credentials once only, parses session cookies from raw Set-Cookie/Set-Cookie2 response headers, and rejects anonymous id=-1 sessions.
- Adds a loopback TCP regression test that proves the token request and login submission share one accepted socket.
- Keeps router discovery read-only and retains the Copy error details button.

## Verification boundary

CI can validate the raw HTTP implementation and its same-socket behavior using a local mock router, as well as build, startup, install and uninstall. Only the user's local router can confirm its exact firmware profile and account permissions.

Do not repeatedly retry login after a failed credential submission.
