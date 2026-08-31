# Auth App

Auth App is a full-stack email/password authentication challenge implemented
with Spec-Driven Development. The current product scope is intentionally
focused on registration, first-party login, and a protected dashboard.

## Stack

- .NET 8 and ASP.NET Core Web API
- Angular 21 standalone client
- Spartan UI with Tailwind CSS v4 for shadcn-style accessible primitives
- SQLite, persisted in a Docker named volume and managed by EF Core migrations
- Docker Compose and Nginx

Spartan's generated styles are copied into `frontend/libs/ui`, so the design
system remains part of the repository and can be reviewed or changed locally.

## Start with Docker

Docker and Docker Compose are the only required tools for the evaluator. From
the repository root, optionally copy `.env.example` to `.env`, then run:

```bash
docker compose up --build
```

Open the client at [http://localhost:8080](http://localhost:8080). The client
proxies `/api` and `/health` to the internal backend service.

Stop the application with:

```bash
docker compose down
```

To remove the local SQLite data volume as well:

```bash
docker compose down -v
```

### Local authentication configuration

Compose defaults to the `Development` environment because the documented
browser flow uses HTTP on `localhost`; in that local-only environment the
refresh cookie is not marked `Secure`. Outside Development, refresh cookies
require HTTPS and the application rejects the documented development signing
key. Production operators must provide their own signing key through
`JWT__SIGNING_KEY`.

`JWT__REFRESH_EXPIRATION_DAYS` controls the refresh-session lifetime and
defaults to 30 in `compose.yaml` and `.env.example`. Change it in a local
`.env` file when a different local session duration is needed.

## Start manually without Docker

For local development, install .NET 8 SDK, Node.js 20, and npm. Run the API
and client in separate terminals from the repository root.

Terminal 1 — backend:

```bash
dotnet restore backend/AuthApp.sln
dotnet run --project backend/src/AuthApp.Api/AuthApp.Api.csproj -- --urls http://localhost:8080
```

The API is available at `http://localhost:8080`; its health endpoint is
`http://localhost:8080/health`.

Terminal 2 — frontend:

```bash
npm --prefix frontend ci
npm --prefix frontend start -- --host localhost --port 4200
```

Open the client at `http://localhost:4200`. The committed `package-lock.json`
is the source of truth for reproducible installs, so use `npm ci` for a clean
or CI-style installation. Use `npm install` only when you intentionally want
to change dependencies and update the lockfile. `npm install --frozen-lockfile`
is not the npm command for this project; that flag belongs to other package
managers such as pnpm. Alternatively, run `cd frontend`, then use `npm ci` and
`npm start -- --host localhost --port 4200`. The root route redirects to
`/login`; registration is available at `/register`, and successful login opens
the protected `/dashboard` route.

### npm lifecycle scripts

The frontend `package.json` contains an `allowScripts` policy for the trusted
native/tooling dependencies required by Angular and Spartan UI. Keep this
policy when using current npm/Node versions; removing it can prevent native
build scripts from running and cause misleading dependency-resolution errors.
If npm reports a new pending script after a dependency update, review it and
approve it with `npm approve-scripts` before committing the updated policy.

Do not commit `.env` or real signing keys. The values in `.env.example` are
development placeholders. The UI environment label is informational only; it
does not control authentication, token handling, or authorization.

## Registration and login

Open `/register` in the browser to create an account, or use `/login` to sign
in with an existing account. The root route redirects to `/login`.
The form submits the following request to `POST /api/auth/register`:

```json
{
  "name": "Ada Lovelace",
  "email": "ada@example.com",
  "password": "secret123",
  "confirmPassword": "secret123"
}
```

A successful registration returns `201 Created` with the minimal response
`{ "id": "...", "name": "Ada Lovelace", "email": "ada@example.com" }`.
Names must contain at least three non-whitespace characters, the email must be
valid, the password must contain at least six characters, and confirmation must
match. Invalid input returns `400`; a case-insensitive duplicate email returns
`409 Conflict` with code `email_already_registered`.

Registration does not log the user in. Login uses a first-party JWT access
token and an opaque rotating refresh token in an HttpOnly cookie. The access
token and minimal user object are held in Angular memory only; neither token is
stored in localStorage or sessionStorage. Social login is out of scope.
Passwords and password hashes are never returned or stored in browser state.

The API supports `POST /api/auth/login`, `POST /api/auth/refresh`,
`POST /api/auth/logout`, and protected `GET /api/auth/me`. Refresh-token
rotation and server-side revocation are persisted in SQLite. Public page loads
do not refresh automatically; protected navigation and an expired API request
recover the session lazily.

## Repository layout

```text
backend/       .NET modular monolith and tests
frontend/      Angular client and repository-owned Spartan components
docs/          SDD specification, implementation plans, and ADRs
compose.yaml   local evaluator startup
```

## Foundation status

The current foundation includes the solution boundaries, health endpoint,
Angular shell, Spartan theme, Nginx routing, Docker Compose wiring,
registration, first-party login, rotating refresh sessions, and a protected
dashboard. The next feature slices are:

1. End-to-end and Docker smoke validation
2. Profile management

Future UI enhancement: add an accessible light/dark theme toggle with a
persisted user preference.

Authentication uses email/password credentials and a first-party JWT bearer
token owned by this API. Social logins are not supported because they are not
part of the challenge scope.

## SDD artifacts

The approved foundation, registration, and login designs are in:

- `docs/superpowers/specs/2026-08-30-auth-app-design.md`
- `docs/superpowers/specs/2026-08-30-registration-design.md`
- `docs/superpowers/specs/2026-08-31-login-jwt-design.md`

Implementation is organized into focused commits on the feature branch
`feature/login-jwt`; it is kept separate from `main` until review and merge.
