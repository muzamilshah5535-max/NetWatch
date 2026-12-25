# NetWatch 0.5.11 — Huawei token cookie correction

This is a corrective follow-up to build 61.

## Additional issue corrected

The persistent-socket implementation introduced in 0.5.10 kept GetRandCount.asp and login.cgi on one socket, but the token request did not carry the Huawei pre-login cookie. The router UI's expected pre-login context must accompany the token request as well as the login submission. Both the GET token request and its POST fallback now send the same pre-login cookie; login.cgi continues to use that cookie on the same connection.

## Automated verification

The loopback mock-router regression test now checks that:
- The token request is the first request.
- The token request contains Cookie: body=Language:english:id=-1.
- The login submission is the second request on the same accepted TCP socket.
- The login submission also contains the pre-login cookie.
- The response token and session cookie are parsed.

The test does not prove the user's ISP-customized HG8145V5 accepts this exact dialect. That can only be confirmed against the physical router. The implementation is read-only and submits the account credentials only once per login attempt.

## Security

Do not repeatedly retry rejected router logins. Credentials, tokens, and session cookies are not written to diagnostic output.
