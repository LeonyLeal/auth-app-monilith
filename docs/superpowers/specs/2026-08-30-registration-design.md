# Registration Feature Specification and Technical Design

**Status:** Approved for specification review
**Date:** 2026-08-30
**Branch:** `feature/registration`
**Parent specification:** `docs/superpowers/specs/2026-08-30-auth-app-design.md`

## 1. Goal

Deliver the first product vertical slice: an anonymous visitor can create an
account with a name, email, password, and password confirmation. The slice must
persist the user safely in SQLite, expose a stable HTTP contract, and provide a
usable Angular registration experience without implementing login or JWT yet.

## 2. Scope

### Included

- `POST /api/auth/register`.
- `User` domain aggregate and registration application use case.
- EF Core SQLite persistence for users.
- Case-insensitive email uniqueness.
- Platform password hashing.
- Reusable validation and conflict errors mapped to Problem Details-style JSON.
- EF Core migration for the `Users` table.
- Angular registration form using the repository-owned Spartan UI components.
- Backend and frontend automated tests.
- Documentation of the registration contract and local validation commands.

### Excluded

- Login and JWT issuance.
- Refresh tokens, token revocation, route guards, or session storage.
- Dashboard, profile editing, password reset, and email verification.
- Social login or any external identity provider.
- Roles, permissions, administrative screens, or audit history.
- Generated SQLite database files committed to Git.

## 3. User flow

1. An anonymous visitor opens the registration page.
2. The visitor enters name, email, password, and password confirmation.
3. Angular validates required fields, formats, minimum lengths, and matching
   passwords before submission.
4. The API validates the same rules independently.
5. The API trims the display name and canonical email, derives a normalized
   email for uniqueness, hashes the password, and stores the user.
6. The API returns `201 Created` with only the new user's `id`, `name`, and
   `email`.
7. Angular shows a success message and offers navigation to the future login
   page.

If the request is invalid, Angular displays field-level feedback. If the email
already exists, Angular displays a safe duplicate-email message without
revealing password or account details.

## 4. HTTP contract

### `POST /api/auth/register`

Request body:

```json
{
  "name": "Ada Lovelace",
  "email": "Ada@example.com",
  "password": "secret123",
  "confirmPassword": "secret123"
}
```

Success response:

- Status: `201 Created`.
- Content type: `application/json`.
- Body:

```json
{
  "id": "00000000-0000-0000-0000-000000000000",
  "name": "Ada Lovelace",
  "email": "Ada@example.com"
}
```

The response does not require a `Location` header because this slice does not
introduce a public user resource route. No token, password, password hash,
normalization key, or internal persistence field may appear in the response.

Validation failure:

- Status: `400 Bad Request`.
- Stable error code: `validation_error`.
- Body shape:

```json
{
  "type": "https://httpstatuses.com/400",
  "title": "Validation failed",
  "status": 400,
  "code": "validation_error",
  "errors": {
    "name": ["Name must contain at least 3 characters."],
    "confirmPassword": ["Password confirmation must match the password."]
  },
  "traceId": "00-example"
}
```

Duplicate email:

- Status: `409 Conflict`.
- Stable error code: `email_already_registered`.
- Body shape:

```json
{
  "type": "https://httpstatuses.com/409",
  "title": "Email is already registered",
  "status": 409,
  "code": "email_already_registered",
  "traceId": "00-example"
}
```

Unexpected failures use the existing generic `500` error handling and expose a
trace ID only. Database provider details, SQL statements, hashes, and stack
traces are logged server-side but are not returned to the client.

## 5. Validation rules

The server is authoritative, and the Angular form mirrors these rules for
immediate feedback.

| Field | Rule | Canonical value |
|---|---|---|
| `name` | Required after trimming; 3 to 100 characters after trimming | Trim outer whitespace |
| `email` | Required; valid email format; at most 254 characters after trimming | Trim outer whitespace |
| `password` | Required; at least 6 characters | Preserve for hashing only |
| `confirmPassword` | Required; exactly matches `password` | Never persist |

Whitespace-only names, emails, passwords, and confirmations are invalid. Email
uniqueness is checked using an invariant case-insensitive normalized value. The
display email is trimmed but otherwise preserves the submitted casing on first
registration.

The database unique index is the final concurrency safeguard. If two requests
race for the same normalized email, the repository translates the uniqueness
failure into `email_already_registered` rather than exposing SQLite details.

## 6. Backend design

The feature keeps the existing modular-monolith dependency direction:

```text
AuthApp.Api
  -> AuthApp.Application -> AuthApp.Domain
  -> AuthApp.Infrastructure -> AuthApp.Application and AuthApp.Domain
```

### Domain

`User` is the initial aggregate. It owns identity, display data, canonical email
data, password hash, and timestamps. The domain type does not depend on ASP.NET,
EF Core, HTTP, or JWT packages.

The aggregate constructor/factory receives already validated values and enforces
the invariants that must remain true after creation. It does not hash passwords;
hashing is an application/infrastructure concern.

### Application

The registration use case is
`AuthApp.Application.Features.Auth.Register.RegisterUserHandler`. It coordinates
validation, email lookup, password hashing, aggregate creation, persistence, and
response mapping. It depends on these ports:

```csharp
namespace AuthApp.Application.Common.Abstractions.Persistence;

public interface IUserRepository
{
    Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);
}

namespace AuthApp.Application.Common.Abstractions.Security;

public interface IPasswordHasher
{
    string Hash(User user, string password);
}
```

The handler and ports are application-owned; their implementations remain
independent of EF Core and ASP.NET Core.

The use case returns a minimal user result containing only `Id`, `Name`, and
`Email`. Request DTOs and response DTOs remain separate so password fields
cannot leak through object reuse.

### Infrastructure

Infrastructure adds:

- `AuthDbContext` with a `DbSet<User>`.
- Entity configuration for lengths, required fields, timestamps, and the unique
  normalized-email index.
- A SQLite implementation of `IUserRepository`.
- An adapter around the platform password-hashing component.
- A checked-in EF Core migration that creates the `Users` table.

The connection string comes from `ConnectionStrings:Default`, with the Compose
default pointing to `/app/data/auth.db`. The API applies pending migrations at
startup so a clean evaluator environment can create its database automatically.

### API

The API layer adds a registration request DTO, a minimal response DTO, and an
`AuthController` route under `/api/auth`. It maps application outcomes to HTTP
responses and delegates validation/business decisions to the application layer.

The global exception handler is extended only where needed to map validation,
conflict, and database-uniqueness failures consistently. It must not duplicate
registration rules inside controller methods.

## 7. Data model

The `Users` table contains:

| Column | Type/constraint | Purpose |
|---|---|---|
| `Id` | GUID primary key | Server-generated identity |
| `Name` | Required text, maximum 100 characters | Display name |
| `Email` | Required text, maximum 254 characters | Canonical display email |
| `NormalizedEmail` | Required text, maximum 254 characters, unique index | Case-insensitive lookup |
| `PasswordHash` | Required text, maximum 500 characters | Platform-generated hash |
| `CreatedAtUtc` | Required UTC timestamp | Creation audit field |
| `UpdatedAtUtc` | Required UTC timestamp | Last modification field |

Passwords are never stored in plain text. The normalized email is an internal
lookup field and is never returned by the API.

## 8. Frontend design

The registration route is added under `features/auth`. The feature contains a
standalone page component and a small API-facing service or facade. It uses the
existing repository-owned Spartan components and follows the current Angular
standalone conventions.

The form contains:

- Name input.
- Email input.
- Password input.
- Password confirmation input.
- Submit button with a loading state.
- Field-level validation messages.
- A safe API error message for duplicate email or unexpected failure.
- A success state linking to `/login`, even if the login route is delivered by
  the next feature slice.

The client does not store a token and does not add an authentication interceptor
in this feature. The registration service sends JSON to `/api/auth/register`,
which works with both the Nginx same-origin proxy and the documented local API
configuration.

## 9. Testing strategy

### Backend unit tests

- Reject a name shorter than three trimmed characters.
- Reject an invalid or whitespace-only email.
- Reject a password shorter than six characters.
- Reject a confirmation that does not match the password.
- Trim the name and email used to create the aggregate.
- Derive the same normalized email for casing variants.
- Return a conflict when the repository reports an existing normalized email.
- Hash the password and ensure the result is not the submitted password.
- Map the result to only `id`, `name`, and `email`.

### Backend integration tests

Using a test SQLite database:

- Valid registration returns `201` and persists one user.
- The response does not contain `password`, `confirmPassword`,
  `passwordHash`, or `normalizedEmail`.
- Invalid input returns `400` with field-level errors.
- A case-insensitive duplicate email returns `409` with
  `email_already_registered`.
- A database uniqueness race/failure is translated to the same safe conflict
  response.
- Applying migrations creates the expected `Users` table and index.

### Frontend tests

- The form marks required and invalid fields before submission.
- A mismatched password confirmation prevents submission.
- A valid form sends the expected request shape.
- A successful `201` response renders the success state.
- A `409` response renders a duplicate-email message.
- A `400` response maps field errors to the corresponding controls.
- Submission state prevents duplicate submits while the request is pending.

## 10. Operational validation

The feature is complete only when these checks pass from the feature worktree:

```powershell
dotnet build backend/AuthApp.sln
dotnet test backend/AuthApp.sln
npm.cmd run build --prefix frontend
npm.cmd test --prefix frontend -- --watch=false --browsers=ChromeHeadless
git diff --check
```

Docker smoke validation remains a later project-level check after login,
dashboard, and profile slices are available. This feature must nevertheless
keep the Compose startup path compatible with the existing `/app/data` volume
and environment configuration.

## 11. Commit sequence

The feature branch will use focused commits so each change is reviewable:

1. `docs: specify registration feature` — this specification.
2. `test: define registration backend behavior` — failing backend tests.
3. `feat: persist registered users` — domain, application, infrastructure,
   migration, and API implementation needed to pass backend tests.
4. `test: define registration frontend behavior` — failing Angular tests.
5. `feat: add registration form` — Angular page, service, validation, and UI.
6. `docs: document registration flow` — only if the implementation introduces
   new startup or API usage instructions.

Each implementation commit must leave its relevant tests passing. The branch
will be reviewed before merging into `main`.
