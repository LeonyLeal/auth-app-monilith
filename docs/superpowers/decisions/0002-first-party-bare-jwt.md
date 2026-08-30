# ADR 0002: Use First-Party Bare JWT Bearer Authentication

**Status:** Accepted for initial baseline  
**Date:** 2026-08-30

## Context

The application needs login and protected routes. The challenge permits a free architecture, and the desired solution should not depend on a hosted or third-party identity provider.

## Decision

The API will hash passwords, verify credentials, issue signed JWT access tokens, and validate those tokens through ASP.NET Core JWT bearer middleware. The token will contain only the user identity and standard lifetime claims.

## Consequences

- Authentication ownership and behavior remain visible in the repository.
- No external account or infrastructure is required.
- Logout is client-side token removal because refresh-token and revocation features are out of scope.
- Signing-key protection and HTTPS remain deployment responsibilities.
