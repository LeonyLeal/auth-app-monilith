# Auth App Repository Instructions

These instructions apply to the entire repository. Keep all implementation,
tests, specifications, and documentation within the boundaries of this
full-stack modular monolith.

## Project structure

```text
backend/
  src/AuthApp.Api/             HTTP endpoints, middleware, API contracts
  src/AuthApp.Application/     use cases, ports, application errors
  src/AuthApp.Domain/          domain entities and domain rules
  src/AuthApp.Infrastructure/  EF Core, SQLite, JWT, password/security adapters
  tests/                        unit and integration tests

frontend/
  src/app/core/                shared Angular services, auth, guards, interceptors
  src/app/features/            feature screens and feature-specific behavior
  libs/ui/                     repository-owned Spartan UI components

docs/superpowers/
  specs/                        approved product and technical specifications
  plans/                        implementation plans
  decisions/                    architecture decision records
```

The backend is one deployable application. It is a modular monolith, not a
microservice system. Do not introduce service-to-service networking, message
brokers, distributed caches, or separate deployables unless an approved
specification explicitly requires them.

Respect these dependency directions:

```text
Api -> Application -> Domain
Infrastructure -> Application and Domain
```

Application and Domain must not depend on ASP.NET, EF Core, SQLite, Angular,
HTTP cookie types, or infrastructure implementations. Infrastructure adapts
external technologies behind application abstractions.

## Spec-Driven Development

For a new feature or behavior change, use this order:

1. Understand the request and existing project state.
2. Brainstorm the design and obtain approval.
3. Create or update the relevant specification under `docs/superpowers/specs/`.
4. Create an implementation plan under `docs/superpowers/plans/` when the work
   has multiple steps.
5. Write failing tests first.
6. Implement the smallest behavior that makes the tests pass.
7. Review the diff independently when the change is security-sensitive or
   crosses application boundaries.
8. Run the relevant full verification commands before claiming completion.

When a user asks for a fix, first check whether the approved specification
still describes the desired behavior. If the fix changes a requirement,
boundary, data flow, security rule, or acceptance criterion, update the
specification before or together with the implementation. Keep the update
focused on the requested boundary; do not use a fix as a reason to add
unrequested features.

For a cross-layer feature that changes both applications, split the
implementation plan by application. Create one backend plan named
`docs/superpowers/plans/YYYY-MM-DD-<feature>-backend.md` and one frontend plan
named `docs/superpowers/plans/YYYY-MM-DD-<feature>-frontend.md`. A shared
specification and API contract must be written before both plans. Each plan
must declare its files, interfaces, tests, dependencies, and execution order;
do not combine backend and frontend implementation tasks in one plan.

All repository-authored code, tests, specifications, and documentation should
be written in English unless the user explicitly requests another language.

## Backend rules

- Keep HTTP concerns in `AuthApp.Api`.
- Keep use-case orchestration and interfaces in `AuthApp.Application`.
- Keep business invariants in `AuthApp.Domain`.
- Keep EF Core, SQLite, JWT, password hashing, and cryptographic adapters in
  `AuthApp.Infrastructure`.
- Use EF Core migrations for schema evolution. Do not commit generated runtime
  SQLite database files, WAL files, secrets, or local credentials.
- Preserve generic error responses and avoid exposing database existence,
  password details, token values, or internal exception messages.
- Add or update unit tests for application/domain behavior and integration
  tests for HTTP, persistence, and security boundaries.

## Frontend rules

- Use Angular standalone APIs and keep feature behavior under
  `frontend/src/app/features`.
- Put shared cross-feature behavior under `frontend/src/app/core`.
- Use Spartan UI components and the existing Tailwind design language for new
  screens. Do not replace the UI system with an unrelated component library.
- Use relative `/api` URLs so both the Angular development proxy and Docker
  Nginx routing remain valid.
- Keep access tokens in runtime memory only. Never put access tokens, refresh
  tokens, or sensitive user data in `localStorage`, `sessionStorage`, query
  strings, or logs.
- Refresh tokens remain HttpOnly cookies managed by the API; JavaScript must
  not read or display them.

## Authentication boundaries

- Authentication is first-party email/password only; social login is out of
  scope unless the specification changes.
- JWT access tokens are signed with HMAC-SHA256 and contain only the approved
  claims.
- Passwords are hashed through the existing ASP.NET Core Identity password
  hasher; they are never reversible or returned by the API.
- Refresh tokens are cryptographically random, rotated, revocable server-side,
  and stored in SQLite only as SHA-256 hashes.
- Production refresh cookies are HttpOnly, Secure, SameSite=Strict, and
  host-only. Development HTTP behavior must remain explicitly development-only.

## Dependency installation and verification

Do not reinstall dependencies after every task.

- Use `npm ci` only when the frontend dependencies are missing, the lockfile or
  dependency manifest changed, a clean environment is required, or as part of
  final/CI-style verification.
- Use `npm install` only when intentionally changing frontend dependencies and
  updating `package-lock.json`. Do not use `npm install --frozen-lockfile`;
  that is not the npm workflow for this repository.
- Use `dotnet restore` only when backend project/package references changed,
  packages are missing, a clean environment is required, or as part of final
  verification. Use `--no-restore` for repeated test/build commands when the
  restore state is already valid.
- Preserve the frontend `allowScripts` policy when using current Node/npm
  versions. Review any new native script approval before committing it.

Typical verification commands:

```bash
npm --prefix frontend test -- --watch=false --browsers=ChromeHeadless
npm --prefix frontend run build
dotnet test backend/AuthApp.sln --no-restore
```

If a clean environment or changed dependencies requires installation, run the
appropriate restore/install once, then reuse the installed dependencies.

## Git and worktrees

- Keep `main` stable and use a focused feature branch for feature work.
- Prefer one coherent commit per feature or fix, with tests and documentation
  included when they belong to that change.
- Do not push, merge, reset, force-push, or delete branches unless the user
  explicitly requests it.
- Preserve existing user edits, untracked challenge materials, and unrelated
  worktree changes. Never use destructive cleanup to make a branch look clean.
- Before commit or merge, inspect `git status`, review the diff, and run the
  relevant verification commands.
- Do not commit secrets, `.env` files, generated databases, build output, or
  dependency directories.

## Scope discipline

Prefer the simplest design that satisfies the approved specification. Avoid
premature abstractions, speculative configuration, broad refactors, and new
infrastructure. If a requested change appears to exceed the current
specification or monolith boundaries, stop and explain the conflict before
implementing it.
