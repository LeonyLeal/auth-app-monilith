# ADR 0005: Use Two Application Roots with Docker Compose

**Status:** Accepted for the initial foundation
**Date:** 2026-08-30

## Context

The evaluator must be able to start the full challenge without installing the
.NET SDK, Node.js, Angular CLI, or SQLite. The repository also needs a clear
boundary between the .NET API and Angular client while remaining simple enough
for a hiring challenge.

## Decision

Use `backend/` and `frontend/` as the two application roots, orchestrated by a
root `compose.yaml` with two services:

- `backend`: .NET 8 ASP.NET Core API, with the only access to SQLite.
- `frontend`: Angular 21 production build served by Nginx.

Nginx serves the SPA, proxies `/api` and `/health` to the backend, and the
backend receives a named volume mounted at `/app/data` for the SQLite database.
The database file is not committed; EF Core migrations will create and update
it in a later feature slice.

Spartan UI with Tailwind CSS v4 is used for the Angular visual system. Its
generated component styles are copied into `frontend/libs/ui` so they remain
owned by the project. The backend uses .NET 8, and the frontend uses Angular
21 to satisfy the current Spartan UI compatibility range.

## Consequences

- `docker compose up --build` is the evaluator's single startup path.
- Browser requests use one origin, avoiding development-only CORS coupling.
- SQLite persistence survives normal `docker compose down` and is removed only
  by `docker compose down -v`.
- The initial foundation remains a modular monolith rather than introducing
  distributed-service operational overhead.
- Docker availability is required to validate the complete startup path; it is
  not required by the application design itself.
