# ADR 0004 — Same-origin cookie session instead of a JWT in browser storage

**Status:** Accepted

## Context

The SPA is served by the API from the same origin. A common SPA pattern is to store a JWT in
`localStorage` and send it as a bearer token, but any XSS can then exfiltrate the token. For a banking
portal, session theft is the more serious risk.

## Decision

- ASP.NET Core **cookie authentication** issues an **HttpOnly, SameSite=Strict** session cookie
  (`Secure` whenever the request is HTTPS, including behind a TLS-terminating proxy via forwarded headers).
  JavaScript cannot read it, and browsers never attach it to cross-site requests.
- 20-minute sliding session. A fresh cookie is issued on every sign-in, which prevents session fixation.
- The API answers `401`/`403` instead of redirecting, and the SPA's query cache clears the session on any `401`
  so the route guard sends the customer back to sign in (with a validated, same-site-only `returnTo`).
- Passwords are verified with ASP.NET Core Identity's PBKDF2 hasher. Unknown e-mails still run a full hash, and
  the error is identical for "no such user" and "wrong password", so neither timing nor wording enumerates
  accounts.
- `POST /auth/login` is rate-limited per IP (brute-force protection). The rest of the API has a per-customer
  token bucket.
- Data-protection keys (which encrypt the cookie) persist to the data volume, so sessions survive restarts.

## Consequences

- CSRF is mitigated by SameSite=Strict plus JSON-only endpoints, which cross-site HTML forms cannot send
  without a CORS preflight. An explicit antiforgery token would add defence in depth if the portal were ever
  embedded or opened cross-origin.
- In development, Vite proxies `/api` so the browser still sees a single origin, and the cookie behaves exactly
  as in production.
- Integrating a real identity provider (OIDC with the bank's IdP) would replace the demo credential check, not
  the session model. This is the standard "backend-for-frontend" pattern.
