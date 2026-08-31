# Login and Rotating Refresh-Session Specification

**Status:** Approved for implementation planning
**Date:** 2026-08-31  
**Branch:** `feature/login-jwt`  
**Parent:** `docs/superpowers/specs/2026-08-30-auth-app-design.md`

## 1. Goal

Add first-party email/password login and browser session handling to the
registration slice. The API will issue short-lived signed JWT access tokens and
maintain the user session with rotating, server-revocable refresh tokens.

The browser must remain signed in across access-token expiration and page
reloads without placing either token in `localStorage` or `sessionStorage`.

## 2. Scope

### Included

- `POST /api/auth/login`.
- `POST /api/auth/refresh`.
- `POST /api/auth/logout`.
- A protected `GET /api/auth/me` session endpoint.
- First-party JWT access-token creation and ASP.NET Core Bearer validation.
- Opaque refresh-token persistence, rotation, expiration, and revocation.
- An HttpOnly refresh cookie with development and production settings.
- Angular login UI, in-memory session state, interceptor, guard, and logout.
- Generic invalid-credential and invalid-session errors.
- Backend and frontend tests for the token lifecycle and protected access.

### Excluded

- Social login or an external identity provider.
- Password reset, email verification, MFA, roles, or permissions.
- Access-token blacklisting. Access tokens remain valid until their short
  expiration; refresh sessions are the revocable server-side session state.
- Multiple-device session management UI.
- Remember-me policy beyond the configured refresh-session lifetime.

## 3. Decisions

### Access token

- The API creates its own signed JWT using the configured signing key.
- The default lifetime is 10 minutes and is configurable.
- Claims are limited to `sub`, `iss`, `aud`, `iat`, and `exp`.
- User name and email are not copied into the token.
- The Angular client keeps the access token only in a runtime service memory.
- The client sends it with the `Authorization: Bearer <token>` header.

### Refresh token

- The refresh token is an opaque cryptographically random value, not a JWT.
- The raw value is never persisted or returned in a JSON response.
- The database stores only a SHA-256 hash of the token.
- A refresh token is single-use. Every successful refresh revokes the old
  token and creates a replacement token.
- Reuse of a revoked token revokes the whole token family and returns `401`.
- The default absolute lifetime is 30 days and is configurable.
- Logout revokes the current refresh session and clears the cookie.

### Browser storage and refresh timing

- No access token, refresh token, password, or sensitive user data is stored in
  `localStorage` or `sessionStorage`.
- The refresh token is sent by the browser in an HttpOnly cookie and is not
  readable by Angular.
- Public pages such as `/register` and `/login` do not call `/refresh` on load.
- While an access token exists in memory, the API validates it normally.
- When a protected route has no in-memory access token, its guard calls
  `/refresh` once to restore the session.
- When a protected request receives `401` because the access token is expired,
  the interceptor calls `/refresh` and retries the original request once.
- Concurrent requests share one refresh operation; they must not rotate the
  same refresh token concurrently.
- If refresh fails, the client clears in-memory state and navigates to `/login`.

An access token cannot be validated after a full reload because it was kept in
memory and no longer exists in the JavaScript process. The refresh cookie is
the mechanism used to obtain a new access token when a protected route or
request requires one.

## 4. User flows

### Login success

1. The visitor submits email and password.
2. Angular validates required fields and email format.
3. The API trims and normalizes the email for lookup.
4. The API verifies the password against the stored platform hash.
5. The API creates an access JWT and a refresh-session record.
6. The API returns the access token and minimal user data, and sets the refresh
   cookie.
7. Angular stores the access token and user only in memory and navigates to the
   protected dashboard.

### Invalid credentials

Missing users, invalid passwords, malformed credentials, and disabled users
(if that state is added later) return the same generic `401` response. The API
must not reveal whether an email exists.

### Access-token expiration

The API rejects an expired or otherwise invalid Bearer token with `401`. The
Angular interceptor attempts one refresh using the cookie, updates memory, and
retries the original request once. A second `401` ends the session.

### Page reload

The application shell may load without an authentication request. When the
user navigates to a protected route, the route guard uses `/refresh` if no
access token is in memory. If the refresh session is valid, the user continues
without seeing the login page. If not, the guard redirects to `/login`.

### Logout

Angular clears its in-memory session and calls `/api/auth/logout`. The API
revokes the refresh session and expires the refresh cookie. A failed logout
network call must still leave the local session cleared.

## 5. HTTP contract

### `POST /api/auth/login`

Request:

```json
{
  "email": "ada@example.com",
  "password": "secret123"
}
```

Success:

- Status: `200 OK`.
- Sets an HttpOnly refresh cookie.
- Body:

```json
{
  "accessToken": "eyJ...",
  "expiresAtUtc": "2026-08-31T12:10:00Z",
  "user": {
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "Ada Lovelace",
    "email": "ada@example.com"
  }
}
```

The response contains no password, password hash, normalized email, refresh
token, signing key, or internal persistence fields.

Invalid credentials:

- Status: `401 Unauthorized`.
- Stable code: `invalid_credentials`.
- The response is identical for an unknown email and a wrong password.

### `POST /api/auth/refresh`

The request has no JSON body. The browser sends the HttpOnly refresh cookie.

Success:

- Status: `200 OK`.
- Rotates the refresh cookie.
- Returns the same access-token and minimal-user shape as login.

Invalid, expired, revoked, or reused refresh sessions return `401` with stable
code `invalid_session`. Reuse also revokes the refresh-token family.

### `POST /api/auth/logout`

The browser sends the refresh cookie. The API revokes the current refresh
session when present, expires the cookie, and returns `204 No Content`.
Logout is idempotent when the cookie is absent or already invalid.

### `GET /api/auth/me`

The request requires a valid Bearer access token.

Success:

- Status: `200 OK`.
- Body contains only `id`, `name`, and `email`.

Missing, malformed, expired, or invalid credentials return `401` through the
standard Bearer authentication pipeline.

## 6. Cookie and security policy

The refresh cookie is host-only and server-managed. The production policy is:

- `HttpOnly=true`.
- `Secure=true` in HTTPS environments.
- `SameSite=Strict` for this same-origin application.
- `Path=/` when using the `__Host-` cookie prefix.
- No `Domain` attribute.
- An explicit expiration matching the refresh-session lifetime.

Local HTTP development uses `Secure=false` only for localhost compatibility.
Production configuration must reject a missing or weak signing key and must
use HTTPS. Cookie-authenticated refresh and logout requests must validate the
same-origin `Origin` where the platform supports that header; SameSite remains
defense in depth rather than the only CSRF control.

Refresh-session records must not contain raw token values. Token comparison is
constant-time where applicable. Logging must exclude credentials, token values,
passwords, hashes, and cookie contents.

## 7. Backend technical design

The existing dependency direction remains:

```text
AuthApp.Api -> AuthApp.Application -> AuthApp.Domain
           -> AuthApp.Infrastructure -> Application and Domain
```

### Application ports

Extend the existing password-hashing port with password verification and add
focused ports for user lookup, token creation, and refresh-session lifecycle:

- `IUserRepository.GetByNormalizedEmailAsync`.
- `IPasswordHasher.Verify(password, passwordHash)`.
- `IAccessTokenService.Create(user)`.
- `IRefreshSessionStore.Create`, `Rotate`, `Revoke`, and `RevokeFamily`.

Handlers remain independent of ASP.NET Core, EF Core, JWT packages, and cookie
details. Login coordinates lookup, verification, token creation, and response
mapping. Refresh coordinates cookie-token hashing, atomic rotation, and access
token creation. Logout is idempotent and does not expose session existence.

### Infrastructure

Add a `RefreshSessions` table through an EF Core migration:

| Column | Purpose |
|---|---|
| `Id` | Refresh-session identifier |
| `UserId` | Owning user |
| `TokenHash` | Unique hash of the current opaque token |
| `FamilyId` | Groups rotated tokens for reuse response |
| `CreatedAtUtc` | Creation timestamp |
| `ExpiresAtUtc` | Absolute expiration |
| `RevokedAtUtc` | Revocation timestamp, when revoked |
| `ReplacedById` | Rotation lineage |
| `RevocationReason` | Safe operational reason |

Rotation must be atomic. A token may be rotated only if it is unexpired and
not revoked; a concurrent second rotation must observe the revoked state and
trigger family revocation rather than minting another session.

The JWT adapter uses configured issuer, audience, signing key, algorithm, and
expiration. ASP.NET Core authentication validates signature, issuer, audience,
algorithm, lifetime, and clock skew. Authentication failures remain generic to
the client.

### API composition

Configure Bearer authentication and authorization in `Program.cs`. Keep login,
refresh, logout, and registration anonymous; protect `/api/auth/me` and later
dashboard/profile endpoints. Cookie writing and deletion stay in the API layer
so the application layer never depends on HTTP primitives.

## 8. Frontend technical design

Add a feature-level login page under `frontend/src/app/features/auth/login` and
shared session behavior under `frontend/src/app/core/auth`.

- `AuthSessionService` owns the in-memory access token, expiration, and minimal
  current user.
- `AuthApiService` calls login, refresh, logout, and `/me` with relative URLs.
- `authInterceptor` adds Bearer headers to protected API calls and implements a
  single-flight refresh/retry path without intercepting the refresh request.
- `authGuard` allows public routes and calls refresh only when a protected
  route lacks a usable in-memory access token.
- The login form uses the existing Spartan UI directives and mirrors server
  validation without exposing credential details in errors.
- Logout clears memory before making the API request.

The frontend must not decode a JWT as a trust decision. It may use the `exp`
claim only as an optimization for scheduling or deciding whether a token is
obviously expired; the API remains authoritative.

## 9. Testing strategy

### Backend unit tests

- Valid credentials produce a token result and refresh-session creation.
- Unknown email and wrong password produce the same invalid-credentials error.
- Password verification receives the submitted password and stored hash.
- JWT claims and expiration are configured as specified.
- Refresh rotates a valid session and invalidates the previous token.
- Reusing a rotated token revokes its family and returns invalid session.
- Expired and revoked sessions cannot refresh.
- Logout is idempotent and revokes a valid session.

### Backend integration tests

- Login returns `200`, minimal user data, and a refresh cookie.
- Login does not expose password or refresh-token values.
- `/me` accepts a valid Bearer token and rejects missing, malformed, and
  expired tokens.
- Refresh rotates the cookie and returns a new access token.
- Refresh rejects invalid, expired, revoked, and reused tokens.
- Logout revokes the session and clears the cookie.
- A protected endpoint cannot be accessed after the access token expires unless
  refresh succeeds.
- Concurrent refresh attempts do not mint two valid replacements.
- Database migrations create the refresh-session table and indexes.

### Frontend tests

- Login validation prevents invalid submissions.
- A successful login stores state only in the in-memory session service.
- Login errors remain generic.
- The interceptor attaches a Bearer token to protected requests.
- A `401` triggers one shared refresh request and retries the original call.
- A failed refresh clears state and redirects to login.
- The guard refreshes only for protected navigation without a memory token.
- Public route initialization does not call `/refresh`.
- Logout clears local state even if the API request fails.

## 10. Commit sequence

The implementation will use focused commits on `feature/login-jwt`:

1. `docs: specify login and refresh sessions` — this design.
2. `test: define login application behavior` — failing application tests.
3. `feat: add login and token services` — application and infrastructure
   behavior required by the tests.
4. `test: define bearer API behavior` — failing authentication integration
   tests.
5. `feat: configure JWT authentication endpoints` — API composition, cookies,
   migration, and protected session endpoint.
6. `test: define Angular session behavior` — failing client tests.
7. `feat: add login session flow` — login UI, session service, interceptor,
   guard, and logout.
8. `docs: document login and session startup behavior` — updated usage and
   security notes.

Every commit must leave its relevant tests passing. Docker smoke validation
will be repeated after the login slice because cookie behavior and protected
API routing must be checked in the same-origin Compose deployment.
