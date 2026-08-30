# Auth App - Initial Specification and Technical Design

**Status:** Initial baseline for review  
**Date:** 2026-08-30  
**Source:** `docs/Desafio de Contratação de Desenvolvedor Full-Stack (.NET + Angular) - AI First - SDD.pdf`

## 1. Purpose

Build a small, secure, reproducible full-stack user-authentication application for the hiring challenge. The project must demonstrate both a working product and a traceable Spec-Driven Development process.

The implementation will use a first-party authentication flow. The API will create and validate its own JWT bearer tokens; no external identity provider will be used.

## 2. Scope

### In scope

- User registration with name, email, password, and password confirmation.
- Email/password login.
- JWT bearer authentication for protected API routes.
- Protected dashboard with a personalized welcome message.
- Authenticated profile viewing and editing.
- Name, email, and password validation.
- SQLite persistence through EF Core.
- Automated backend and frontend tests.
- Docker Compose startup from a clean machine.
- Versioned specifications, design decisions, implementation plans, and validation artifacts.

### Out of scope

- Roles and permissions.
- Administrative users.
- Refresh tokens or server-side token revocation.
- Password reset.
- Email verification.
- Social login or an external identity provider.
- Audit history, multi-tenancy, or a separate database server.

## 3. Actors and use cases

### Anonymous visitor

#### UC-01: Register

1. The visitor submits name, email, password, and confirmation.
2. The frontend performs immediate validation.
3. The API validates the request again.
4. The API normalizes the email and checks uniqueness.
5. The API hashes the password and stores the user.
6. The API returns `201 Created` without a token or password data.
7. The frontend shows a success message and allows the user to log in.

Alternative outcomes:

- Invalid input returns `400` with field-level errors.
- An existing email returns `409` with a stable error code.

#### UC-02: Log in

1. The visitor submits email and password.
2. The API finds the normalized email and verifies the password hash.
3. The API issues a signed access token.
4. The API returns the token, expiration, and a minimal user object.
5. The frontend stores the token for the browser session and navigates to the dashboard.

Invalid or unknown credentials return the same generic `401 Unauthorized` response.

### Authenticated user

#### UC-03: View dashboard

1. The route guard checks whether a session token exists.
2. The frontend calls `GET /api/users/me` with the bearer token.
3. The API validates the token and returns the current user.
4. The dashboard renders a welcome message containing the current name.

#### UC-04: Edit profile

1. The user opens the profile route.
2. The frontend loads the current profile.
3. The user submits a new name, email, or password.
4. The API validates the request and checks email uniqueness.
5. If changing the password, the user must provide the current password, new password, and confirmation.
6. The API updates the user and returns the updated minimal profile.
7. The frontend shows a success or error message.

## 4. Functional requirements and acceptance criteria

### Registration

- Name is required and contains at least three characters after trimming.
- Email is required and has a valid email format.
- Password is required and contains at least six characters.
- Confirmation matches the password.
- Whitespace-only values are rejected.
- Email uniqueness is case-insensitive.
- Passwords and password hashes never appear in responses.

### Authentication

- A valid email/password pair returns a signed JWT bearer access token.
- Invalid credentials return a generic error and do not reveal whether the email exists.
- The token includes an immutable user identifier and standard lifetime claims only.
- Protected routes reject missing, malformed, invalid, and expired tokens.
- Successful login returns only `id`, `name`, and `email` inside the `user` object.

### Dashboard and profile

- An authenticated user can access the dashboard.
- An unauthenticated user is redirected to login by the frontend.
- The dashboard displays the current user name from the authenticated API response.
- A user can update name and email.
- A user can change the password only with the current password and valid new-password confirmation.
- Duplicate email changes return a conflict without modifying the user.
- Successful profile updates return the updated minimal profile.

### Reproducibility

- `docker compose up` builds and starts the complete application from the repository root.
- The evaluator does not need local .NET, Node.js, Angular CLI, or SQLite installations.
- The SQLite file is created inside the backend container and persisted in a named Docker volume.
- Checked-in EF Core migrations create or upgrade the database automatically.
- Required environment variables are documented in `.env.example` and `README.md`.

## 5. Proposed repository structure

```text
/
├── backend/
│   ├── AuthApp.sln
│   ├── src/
│   │   ├── AuthApp.Api/
│   │   ├── AuthApp.Application/
│   │   ├── AuthApp.Domain/
│   │   └── AuthApp.Infrastructure/
│   └── tests/
│       ├── AuthApp.UnitTests/
│       └── AuthApp.IntegrationTests/
├── frontend/
│   ├── src/app/core/
│   ├── src/app/features/auth/
│   ├── src/app/features/dashboard/
│   └── src/app/features/profile/
├── docs/
│   └── superpowers/
│       ├── specs/
│       └── decisions/
├── compose.yaml
├── .env.example
├── .gitignore
└── README.md
```

The two application roots are `backend/` and `frontend/`. Documentation and operational files remain at the repository root or under `docs/`.

## 6. Technical architecture

The selected architecture is a modular monolith. It is a single deployable business application with explicit internal boundaries, not a distributed system.

### Backend boundaries

- **Api:** controllers/endpoints, DTOs, authentication configuration, global exception handling, and HTTP response mapping.
- **Application:** use cases, validators, application errors, and interfaces such as `IUserRepository` and `ITokenService`.
- **Domain:** user aggregate and invariants independent of HTTP, EF Core, and JWT implementation details.
- **Infrastructure:** EF Core, SQLite, migrations, password hashing adapter, repository implementations, and JWT creation.

### Frontend boundaries

- **Core:** API client, authentication state, token interceptor, route guard, and shared error/loading handling.
- **Auth feature:** login and registration pages.
- **Dashboard feature:** protected welcome page.
- **Profile feature:** profile loading, editing, validation, and feedback.

### UI system

The frontend will use Spartan UI, an Angular component system inspired by the Shadcn UI philosophy, together with Tailwind CSS v4. The accessible behavior primitives remain package dependencies while the styled component code is copied into the repository, keeping the visual layer customizable and reviewable. Only the components needed by this application will be added, such as buttons, fields, inputs, cards, alerts, and loading indicators.

The original React Shadcn UI package will not be used because the application frontend is Angular.

### Runtime topology

```text
Browser
  │
  ▼
Frontend container (Angular build served by Nginx)
  │ /api proxy
  ▼
Backend container (ASP.NET Core API)
  │
  ▼
/app/data/auth.db on a named Docker volume
```

Nginx will serve the Angular application and proxy `/api` to the backend. This gives the browser one origin and avoids unnecessary CORS configuration.

## 7. API contract

The API base path is `/api`.

### `POST /api/auth/register`

Request:

```json
{
  "name": "Ada Lovelace",
  "email": "ada@example.com",
  "password": "secret123",
  "confirmPassword": "secret123"
}
```

Success: `201 Created` with no password or token data.  
Errors: `400` validation failure, `409` duplicate email.

### `POST /api/auth/login`

Request:

```json
{
  "email": "ada@example.com",
  "password": "secret123"
}
```

Response:

```json
{
  "accessToken": "<signed-jwt>",
  "expiresAtUtc": "2026-08-30T14:00:00Z",
  "user": {
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "Ada Lovelace",
    "email": "ada@example.com"
  }
}
```

Success: `200 OK`. Invalid credentials: generic `401 Unauthorized`.

### `GET /api/users/me`

Requires `Authorization: Bearer <access-token>`.  
Success: `200 OK` with the minimal user object.  
Missing or invalid token: `401 Unauthorized`.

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

`currentPassword`, `newPassword`, and `confirmNewPassword` are optional as a group when only name/email changes are requested. They are required as a group for a password change.

Success: `200 OK` with the updated minimal user object.  
Errors: `400` validation/business failure, `401` invalid or missing bearer token, `409` duplicate email.

## 8. Error model

Controlled application failures use reusable, transport-independent exception types:

```text
Application/Common/Errors/
  AppException
  ValidationException
  ConflictException
  ResourceNotFoundException
  InvalidCredentialsException
```

The API global exception handler maps these types to Problem Details-style responses. Each controlled error has a stable machine-readable code and safe public message. Validation errors may include a field-to-errors map.

Unexpected exceptions return a generic `500` response with a trace ID. Internal details are logged server-side and are never returned to the client. EF Core constraint failures are translated to application conflicts rather than exposing SQL details.

## 9. Data model and persistence

The initial aggregate is `User`:

| Field | Rule |
|---|---|
| `Id` | GUID primary key generated by the server |
| `Name` | Trimmed display name, minimum three characters |
| `Email` | Canonical email used for display |
| `NormalizedEmail` | Invariant normalized value with a unique index |
| `PasswordHash` | Platform-generated password hash |
| `CreatedAtUtc` | Server-managed creation timestamp |
| `UpdatedAtUtc` | Server-managed update timestamp |

EF Core migrations are the schema source of truth. The API applies pending migrations during startup for this small single-container challenge. The database file is runtime state and is not committed to Git.

The database volume is named and mounted at `/app/data`. A seed is not required for the core flow; registration provides a deterministic validation path. If an evaluator seed is later added, it must be idempotent, environment-controlled, and documented without committing real credentials.

## 10. JWT and security design

- The API creates and validates its own signed access tokens.
- The client sends tokens using the HTTP Bearer scheme.
- No external authentication provider is used.
- The default access-token lifetime is 30 minutes and is configurable through environment variables.
- Token claims are limited to `sub`, `iss`, `aud`, `iat`, and `exp`.
- User name and email are intentionally excluded from the token because they can change.
- Issuer, audience, signing key, expiration, signature, and algorithm are validated.
- The signing key and token settings are supplied through environment variables.
- Passwords are hashed with the platform password-hashing component and are never logged or returned.
- The frontend keeps the access token for the browser session and removes it on logout.
- Without refresh tokens or revocation, logout is client-side token removal; this limitation is accepted for the challenge.
- Production deployment must use HTTPS. Local Compose may use HTTP for evaluator simplicity.

### Session storage decision

The Angular client will use `sessionStorage` for the access token because the agreed Bearer-header flow needs the token available after a page reload. `sessionStorage` is limited to the current browser tab and is cleared when that tab closes. It is preferred over `localStorage` for this challenge because it avoids longer-lived persistence.

This is a pragmatic browser-client compromise, not a complete XSS defense: JavaScript running in the application origin can read either storage mechanism. An in-memory-only token would reduce persistence exposure but would log the user out on every reload. An HttpOnly/Secure/SameSite cookie or BFF would provide a stronger production browser session, but would be a different authentication design from the requested Bearer-token client.

### Refresh-token and revocation decision

Refresh tokens are not included in the initial implementation. They would require persistent refresh-token records, rotation, expiration, replay detection, revocation, cleanup, additional tests, and a separate browser-storage policy. Server-side access-token revocation is also excluded because a JWT blacklist or per-user token-version lookup would add state and database work to every authenticated request.

The selected design accepts the short period during which a stolen access token remains valid. The 30-minute default limits that window while avoiding the technical debt of a second token lifecycle. Refresh tokens or revocation can be added later if the product gains long-lived sessions, forced logout, multi-device session management, or a higher revocation requirement.

### UI environment label and diagnostics

The frontend may display a non-security environment label configured with values such as `dev`, `client-hml`, or `prod`. This label is informational only: client-side environment values are visible and can be modified by users, so they must never enable security behavior or identify secrets.

An authentication diagnostics panel is not part of the initial product scope. If added for development or homologation, it may display only safe metadata such as the environment label, whether a token is present, and its expiration time. It must never display the complete JWT, signing key, password, or other credentials, and it must be disabled in production builds.

## 11. Testing and validation

### Backend unit tests

- Registration validation and normalization.
- Login credential behavior.
- Password-change rules.
- Application exception types and error codes.
- Domain invariants.

### Backend integration tests

- Registration success and validation failures.
- Duplicate email conflict.
- Login token issuance and invalid credentials.
- Protected current-user endpoint.
- Profile update and password change.
- Migration and SQLite persistence behavior.

### Frontend unit tests

- Login and registration form validators.
- Authentication service state.
- Bearer-token interceptor.
- Protected-route guard.
- Dashboard and profile success/error/loading states.

### Docker smoke test

From a clean checkout, run `docker compose up`, verify the frontend URL, then exercise registration, login, dashboard access, profile update, and restart persistence. The README will contain the exact commands, URLs, environment variables, and cleanup command.

## 12. Architecture options considered

### Minimal layered monolith

Rejected as the primary design because it is fast but tends to mix business rules, persistence, and HTTP concerns, weakening testability and SDD traceability.

### Clean-ish modular monolith

Selected because it provides explicit boundaries and strong testability while remaining one deployable application. Feature-oriented use cases inside the application layer keep the design understandable.

### Vertical-slice architecture

Not selected as the primary structure because it offers excellent feature locality but introduces more shared-concern decisions than this challenge needs. Feature-oriented organization will still be used within the selected layers.

### Committed SQLite file versus migrations

Checked-in database files were rejected as the schema source of truth because they are mutable runtime state and can become stale or difficult to review. Versioned migrations create the same SQLite file automatically in a clean Docker environment and support future schema evolution.

## 13. SDD artifact and Git workflow

The design baseline is documentation-only. Future artifacts will remain versioned under `docs/superpowers/`, with the final README explaining the process.

The repository uses a stable-main, feature-branch workflow:

1. The initial SDD baseline is committed directly to `main`.
2. Each implementation feature starts from the latest approved `main`.
3. Feature branches use names such as `feature/project-foundation`, `feature/registration`, `feature/authentication`, and `feature/profile`.
4. Each branch may contain focused commits for specification, backend, frontend, tests, and documentation.
5. Review feedback is addressed with new commits on the same branch; reviewed history is not rewritten.
6. A feature branch is merged into `main` only after review approval.
7. The next feature starts from the updated `main`.

The implementation order will begin with the project foundation, then registration, authentication, profile management, Docker/documentation, and final quality validation. If feedback affects an earlier feature, work returns to that feature branch before unrelated work continues.

## 14. Initial decisions

The following decisions are part of this baseline:

- Use a modular monolith instead of distributed services.
- Use first-party bare JWT bearer authentication instead of an external provider.
- Use SQLite with EF Core migrations and a Docker volume.
- Use reusable application exceptions mapped by one global API handler.
- Keep API user objects limited to `id`, `name`, and `email`.
- Use a 30-minute access token with `sessionStorage`, without refresh tokens or server-side token revocation.
- Treat `dev`, `client-hml`, and `prod` UI environment labels as informational only.
- Use Spartan UI with Tailwind CSS v4 for the Angular visual system.
- Keep the product limited to the required single-user authentication/profile flow.

The baseline was accepted for implementation on 2026-08-30. The initial
foundation round is now represented by the project-foundation plan and its
focused commits; product feature slices remain intentionally pending.
