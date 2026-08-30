# Auth App

Auth App is a full-stack email/password authentication challenge implemented
with Spec-Driven Development. The product scope is intentionally focused on
registration, login, a protected dashboard, and profile updates.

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

Do not commit `.env` or real signing keys. The values in `.env.example` are
development placeholders. The UI environment label is informational only; it
does not control authentication, token handling, or authorization.

## Repository layout

```text
backend/       .NET modular monolith and tests
frontend/      Angular client and repository-owned Spartan components
docs/          SDD specification, implementation plans, and ADRs
compose.yaml   local evaluator startup
```

## Foundation status

The current foundation includes the solution boundaries, health endpoint,
Angular shell, Spartan theme, Nginx routing, and Docker Compose wiring. The
next feature slices are:

1. Registration and validation
2. First-party bare JWT login and session handling
3. Protected dashboard
4. Profile management
5. End-to-end and Docker smoke validation

Authentication uses email/password credentials and a first-party JWT bearer
token owned by this API. Social logins are not supported because they are not
part of the challenge scope.

## SDD artifacts

The approved specification and design are in
`docs/superpowers/specs/2026-08-30-auth-app-design.md`. Implementation is
organized into focused commits on `main` for the initial round; later feature
rounds will use feature branches after the first repository sync.
