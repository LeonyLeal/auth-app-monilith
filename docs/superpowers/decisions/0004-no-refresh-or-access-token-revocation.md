# ADR 0004: Use Short-Lived Access Tokens Without Refresh or Server-Side Revocation

**Status:** Accepted for initial baseline  
**Date:** 2026-08-30

## Context

The challenge needs a browser login session but does not require long-lived sessions, forced logout, multi-device session management, or immediate token invalidation. Adding refresh tokens or access-token revocation would introduce additional persistent security state and client-side lifecycle rules.

## Decision

Use a configurable 30-minute JWT access token and no refresh-token or server-side access-token revocation subsystem. Store the access token in `sessionStorage` for the challenge browser client, remove it on logout, and require a new login after expiration.

## Alternatives considered

- **Refresh tokens:** rejected initially because they require secure storage, rotation, replay detection, expiration, revocation, cleanup, and additional endpoints/tests.
- **Access-token blacklist:** rejected because it requires server-side state and a revocation lookup for every protected request.
- **Per-user token version:** rejected because it also requires a database or cache lookup on every protected request and complicates concurrent sessions.
- **HttpOnly cookie/BFF:** stronger for browser token protection, but it changes the requested Bearer-header architecture and introduces cookie/CSRF design.

## Consequences

- The implementation is small and stateless at request-validation time.
- A stolen access token remains usable until its short expiration or until the signing key is rotated.
- The solution is appropriate for the challenge but should be revisited for long-lived production sessions or mandatory immediate revocation.
