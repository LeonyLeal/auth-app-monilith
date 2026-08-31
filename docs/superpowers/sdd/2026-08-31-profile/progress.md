# Profile backend verification progress

## Verification matrix

The completed verification evidence is:

```text
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --filter FullyQualifiedName~ProfilePersistenceTests --no-restore
```

Result: `ProfilePersistenceTests` 2/2 passed.

```text
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --filter FullyQualifiedName~ProfileEndpointTests --no-restore
```

Result: `ProfileEndpointTests` 11/11 passed. The endpoint status assertions covered:

- `GET /api/users/me` without a bearer token: `401 Unauthorized`.
- `PUT /api/users/me` without a bearer token: `401 Unauthorized`.
- Authenticated profile retrieval: `200 OK`.
- Authenticated name/email update: `200 OK`.
- Valid password change: `200 OK`.
- Invalid current password: `401 Unauthorized`, code `invalid_credentials`.
- Duplicate email: `409 Conflict`, code `email_already_registered`.
- Three partial-password requests: `400 Bad Request`, code `validation_error`.
- Null required fields: `400 Bad Request`, code `validation_error`.

```text
dotnet test backend/AuthApp.sln --no-restore
```

Result: unit suite 48/48 passed; integration suite 46/47 passed. The one
failure is the existing `RefreshSessionPersistenceTests.Jwt_access_token_contains_only_the_approved_claims_and_validates`
test. Its hard-coded JWT fixture expires at `12:10`, before the current
`13:45` clock. This unrelated authentication fixture was not modified.

```text
git diff --check
```

Result: passed with no whitespace errors.

## Contract alignment

The implementation remains aligned with
`docs/superpowers/specs/2026-08-31-profile-design.md`: profile operations use
authenticated `GET /api/users/me` and `PUT /api/users/me`; `/api/auth/me`
remains unchanged; validation, minimal response shape, safe error codes,
password handling, duplicate-email protection, immutable-subject session
continuity, and out-of-scope decisions remain consistent.

No specification change was required.

## Security and environment notes

This record contains no access tokens, refresh-cookie values, passwords,
password hashes, or database files. The full-suite limitation is confined to
the pre-existing hard-coded JWT fixture described above.
