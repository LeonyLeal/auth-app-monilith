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
`npm start -- --host localhost --port 4200`. The current foundation shell does
not call the API yet; the authentication feature slice will add the client API
integration.

### Troubleshooting inherited Yarn PnP errors

If Angular reports `The Yarn Plug'n'Play manifest forbids importing` while this
project is using npm, check for a `.pnp.cjs` file in a parent directory. A
parent Yarn PnP project can be discovered by Angular's bundler even when this
project has its own `node_modules` and `package-lock.json`. Run the project
from a directory outside that PnP project, or configure the parent Yarn
workspace to ignore this project. Do not delete a parent `.pnp.cjs` unless you
know which workspace owns it.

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
