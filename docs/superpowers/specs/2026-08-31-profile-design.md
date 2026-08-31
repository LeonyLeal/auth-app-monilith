# User Profile Management - Specification and Technical Design

**Status:** Proposed for implementation review; endpoint direction approved
**Date:** 2026-08-31
**Source:** `docs/Desafio de Contratação de Desenvolvedor Full-Stack (.NET + Angular) - AI First - SDD.pdf`
**Related specifications:** `docs/superpowers/specs/2026-08-30-auth-app-design.md`, `docs/superpowers/specs/2026-08-31-login-jwt-design.md`

## 1. Purpose

Add the authenticated user's profile screen and the API behavior needed to
read and update the current user's name, email, and password. This slice must
fit the existing .NET and Angular modular monolith, use the existing first-
party JWT and server-revocable refresh-session design, and return only the
minimal public user representation.

This document resolves the profile route ambiguity in the initial baseline:
profile operations use `GET /api/users/me` and `PUT /api/users/me`. The existing
`GET /api/auth/me` endpoint remains unchanged as the authentication-session
endpoint used by the already implemented auth flow.

## 2. Scope

### In scope

- Authenticated profile retrieval.
- Authenticated name and email updates.
- Optional password change in the same profile update operation.
- Server-side validation and duplicate-email protection.
- Spartan UI profile form with loading, success, and safe error states.
- Updating the in-memory Angular user after a successful profile update.
- Backend unit and integration tests and frontend unit tests.

### Out of scope

- Social login, roles, permissions, administrative profile management, or
  password reset.
- Email verification or email-change confirmation links.
- Avatar upload, additional user fields, audit history, or multi-tenancy.
- Access-token revocation or a new token after a profile update. The current
  JWT contains only the immutable user identifier, so changing name or email
  does not require token replacement.
- Revoking every refresh session after a password change. The current
  challenge scope does not require global session invalidation; this can be a
  future security decision if the product requires it.
- New third-party authentication or UI libraries.

## 3. Actors and use cases

### Authenticated user - view profile

1. The user navigates to `/profile`.
2. The protected route guard ensures the in-memory access token is usable or
   lazily restores the session through the existing refresh flow.
3. The profile feature calls `GET /api/users/me` with the Bearer access token.
4. The API returns the current user's `id`, `name`, and `email`.
5. The form displays the returned name and email. Password controls remain
   blank and are never populated from the API.

### Authenticated user - update profile

1. The user changes the name, email, or password fields.
2. Angular performs immediate validation and prevents duplicate submissions.
3. The API validates the request again, normalizes the email, checks ownership
   and uniqueness, and verifies the current password when a password change is
   requested.
4. The API updates the user atomically and returns the updated minimal user.
5. Angular replaces only the in-memory current-user object. The existing
   access token, expiration, and refresh cookie remain unchanged.

## 4. Functional requirements and acceptance criteria

### Profile retrieval

- `GET /api/users/me` requires a valid Bearer access token.
- A valid request returns exactly `id`, `name`, and `email`.
- Missing, malformed, expired, or invalid access tokens return the existing
  standard `401` response.
- If the token identifies no existing user, the API returns `401` with the
  existing safe `invalid_session` error code.

### Name and email update

- `name` is required, trimmed, and between 3 and 100 characters.
- `email` is required, trimmed, between 1 and 254 characters, and passes the
  same email-address validation used by registration.
- Email uniqueness is case-insensitive using `ToUpperInvariant()`.
- Updating a user's email to its own current value is allowed.
- Updating to another user's email returns `409` with code
  `email_already_registered` and leaves the user unchanged.
- A database uniqueness race is translated to the same safe conflict response.

### Password update

- `currentPassword`, `newPassword`, and `confirmNewPassword` are optional as a
  group when changing only name or email.
- If any password field is supplied, all three password fields are required.
- `currentPassword` must verify against the stored ASP.NET Core Identity
  password hash.
- `newPassword` must be at least 6 characters and must not be whitespace-only.
- `confirmNewPassword` must exactly match `newPassword`.
- An invalid current password returns the generic existing `401` error with
  code `invalid_credentials`; it does not reveal whether another field was
  correct.
- Passwords and password hashes are never returned, logged, persisted in
  plaintext, or included in a JWT.

### Frontend behavior

- `/profile` is protected by the existing `authGuard`.
- The profile page uses the repository-owned Spartan UI components and the
  existing Tailwind design language.
- The page has accessible labels, browser autocomplete attributes, client-side
  validation, loading states, a success message, and safe API error display.
- Client-side name and email validation trims values before applying required,
  length, and email rules. A non-empty password value that is whitespace-only
  is invalid even though the password group remains optional when all three
  fields are empty.
- Password inputs are never initialized with values from the profile response.
- After success, the form reflects the returned name and email and clears all
  password controls.
- The page provides client-side router navigation back to the dashboard so an
  in-memory access token is not discarded by a document reload. The existing
  dashboard logout behavior remains unchanged.

## 5. HTTP contract

The API base path is `/api`. All profile requests use
`Content-Type: application/json` and require `Authorization: Bearer <access-token>`.

### `GET /api/users/me`

Success: `200 OK`

```json
{
  "id": "00000000-0000-0000-0000-000000000000",
  "name": "Ada Lovelace",
  "email": "ada@example.com"
}
```

The response contains no password, password hash, normalized email, token, or
timestamp fields.

### `PUT /api/users/me`

Request:

```json
{
  "name": "Ada Lovelace",
  "email": "ada.updated@example.com",
  "currentPassword": "secret123",
  "newPassword": "newsecret123",
  "confirmNewPassword": "newsecret123"
}
```

For a name/email-only update, the password fields are sent as empty strings by
the frontend and are treated as no password change. The API also accepts null
for those optional fields because HTTP clients may omit optional values.

Success: `200 OK` with the same minimal user shape as the GET response.

Errors:

| Status | Code | Meaning |
|---|---|---|
| 400 | `validation_error` | Request fields or password-group rules are invalid; field errors are returned. |
| 401 | standard Bearer response | The access token is missing or invalid. |
| 401 | `invalid_session` | The token is valid but its user no longer exists. |
| 401 | `invalid_credentials` | The supplied current password is incorrect. |
| 409 | `email_already_registered` | The normalized email belongs to another user. |

For every error, the user row must remain unchanged.

## 6. Backend technical design

The existing dependency direction remains:

```text
AuthApp.Api -> AuthApp.Application -> AuthApp.Domain
           -> AuthApp.Infrastructure -> Application and Domain
```

### Application layer

Add focused profile use cases under
`backend/src/AuthApp.Application/Features/Profile/`:

- `GetProfileHandler` receives a `Guid userId`, loads the user through
  `IUserRepository.GetByIdAsync`, and returns a `ProfileResult`.
- `UpdateProfileHandler` receives the exact fields in `UpdateProfileCommand`,
  validates them, loads the current user, verifies the current password when
  necessary, checks another user's normalized email, hashes a valid new
  password, invokes the domain update method, persists through the repository,
  and returns `ProfileResult`.
- Missing authenticated users map to `InvalidSessionException`.
- Invalid current passwords reuse `AuthenticationException` so the API keeps
  the existing generic credential response.

Extend `IUserRepository` with:

```csharp
Task UpdateAsync(User user, CancellationToken cancellationToken);
```

The existing `GetByNormalizedEmailAsync` is sufficient for duplicate checks;
the handler compares the returned user's ID with the authenticated ID before
raising a conflict. The repository still enforces the database unique index as
the final race-safe boundary.

### Domain layer

Keep `User` independent of ASP.NET Core, EF Core, HTTP, and hashing packages.
Add a method with this exact responsibility:

```csharp
public void UpdateProfile(
    string name,
    string email,
    string normalizedEmail,
    string? passwordHash,
    DateTime updatedAtUtc)
```

The method updates name, email, normalized email, and optionally the password
hash, then sets `UpdatedAtUtc`. It rejects empty required values with domain
argument exceptions. Input length and password policy remain application
validation rules, matching the existing registration boundary.

### Infrastructure layer

`SqliteUserRepository.UpdateAsync` attaches or updates the detached user and
calls `SaveChangesAsync`. It translates SQLite error 2067 involving
`NormalizedEmail` into the existing `ConflictException` with
`email_already_registered`. No schema migration is needed because the current
`Users` table already contains all fields required by profile updates and the
unique normalized-email index.

### API layer

Add `UsersController` at `backend/src/AuthApp.Api/Controllers/UsersController.cs`
with `[Route("api/users")]`, `[Authorize]`, and these actions:

```text
GET /api/users/me -> GetProfileHandler -> 200 ProfileResponse
PUT /api/users/me -> UpdateProfileHandler -> 200 ProfileResponse
```

The controller extracts the `sub` claim as a `Guid`, maps an invalid subject to
`Unauthorized`, and maps request nulls to empty strings for required fields.
It must not move refresh-cookie behavior or modify `AuthController`'s existing
login, refresh, logout, or `/api/auth/me` contracts.

Reuse the existing global exception handler and stable error types. Update the
conflict title only if necessary to remain accurate for both registration and
profile email conflicts; do not expose database messages.

## 7. Frontend technical design

### API and session state

Create a feature-level `ProfileApiService` under
`frontend/src/app/features/profile/` with:

```typescript
getProfile(): Observable<AuthUser>
updateProfile(request: UpdateProfileRequest): Observable<AuthUser>
```

Both methods call `/api/users/me` with `withCredentials: true`. The existing
auth interceptor supplies the Bearer header and refresh/retry behavior.

Add this model beside the existing auth models:

```typescript
export interface UpdateProfileRequest {
  name: string;
  email: string;
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}
```

Add `updateUser(user: AuthUser): void` to `AuthSessionService`. It replaces
only the in-memory user and leaves the access token and expiration untouched.

The existing auth interceptor may refresh and retry a protected request after a
standard bearer `401`, but it must not refresh, retry, or clear the session when
the API returns the structured `401` code `invalid_credentials` for a profile
password check. That response is a form-level credential error while the
access-token session remains usable.

### Profile component

Create a standalone `ProfileComponent` under
`frontend/src/app/features/profile/` using reactive forms and the existing
Spartan imports for card, label, input, button, and alert/status presentation.
The form controls are `name`, `email`, `currentPassword`, `newPassword`, and
`confirmNewPassword`. Password fields are optional as a group in the UI; when
one is touched, the component displays the group validation requirements and
sends all three values.

The component loads the profile once on initialization, shows a non-destructive
error state if loading fails, disables the submit button while saving, maps
server field errors to the appropriate controls, and displays a generic safe
message for unexpected failures. On success it calls `session.updateUser`,
resets password controls, and displays a success message.

Add a protected lazy route at `/profile` and a dashboard link. Do not change
the existing logout sequence or introduce Web Storage.

## 8. Testing strategy

### Backend unit tests

- Retrieval returns the minimal result for an existing user.
- Retrieval of a missing user throws `InvalidSessionException`.
- Name/email update trims and normalizes values.
- Invalid name and email produce field-level validation errors.
- A name/email-only update does not call password verification or hashing.
- Partial password fields produce field-level validation errors.
- A valid password change verifies the current password, hashes the new
  password, and persists the updated user.
- An invalid current password produces `invalid_credentials` and does not
  persist.
- Whitespace-only new passwords are rejected and do not persist.
- Duplicate email for another user produces `email_already_registered` and
  does not persist.

### Backend integration tests

- Authenticated GET `/api/users/me` returns exactly `id`, `name`, and `email`.
- GET and PUT reject missing bearer authentication.
- PUT updates name/email and returns the new minimal profile.
- PUT changes the password only with a valid current password and matching
  confirmation.
- Duplicate email leaves the original user unchanged.
- The updated user can still use the current access token because its subject
  is immutable.
- The existing `/api/auth/me`, refresh, and logout tests remain green.

### Frontend tests

- Profile API methods use `/api/users/me`, the correct HTTP verbs, JSON body,
  and credentials.
- `AuthSessionService.updateUser` changes only the current user.
- The profile route is protected and lazy-loads the component.
- The component loads and displays profile data without populating password
  controls.
- Client validation blocks invalid submissions.
- Client validation rejects whitespace-only names and new passwords.
- A successful update sends the expected request, updates in-memory user data,
  clears password controls, and shows success feedback.
- A profile `invalid_credentials` response does not trigger token refresh or
  clear the in-memory session.
- Dashboard navigation uses the Angular router without a document reload.
- Validation and generic API errors are rendered safely.
- Duplicate submissions are prevented while the request is pending.

## 9. Delivery and compatibility

Implementation occurs on `feature/profile` after this specification and both
application-specific plans are approved. The backend plan is executed first
because it establishes the HTTP contract; the frontend plan then consumes the
stable contract with mocked API tests before integration verification.

Recommended focused commits are:

1. `docs: specify profile management and split application plans`
2. `test: define profile backend behavior`
3. `feat: add profile backend behavior`
4. `test: define profile frontend behavior`
5. `feat: add profile frontend behavior`
6. `docs: verify profile management`

Every implementation commit must keep its relevant tests passing. No generated
SQLite file, secret, token, dependency directory, or unrelated refactor may be
included.

## 10. Review gate

This specification intentionally leaves the existing auth session contract
unchanged while standardizing profile reads and writes on `/api/users/me`.
Implementation must not begin until the user approves the complete profile
validation, error, session-continuity, and UI behavior described here.
