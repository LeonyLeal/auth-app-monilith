# Project Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox syntax for tracking.

**Goal:** Create a buildable .NET/Angular project foundation that starts through Docker Compose and is ready for feature-by-feature implementation.

**Architecture:** Use a modular monolith with an ASP.NET Core 8 API split into API, Application, Domain, and Infrastructure projects. Use an Angular 20 standalone frontend with Spartan UI and Tailwind CSS v4, served by Nginx, with Nginx proxying /api requests to the backend. SQLite will be mounted as a named volume for later EF Core migrations.

**Tech Stack:** .NET 8 SDK/runtime, ASP.NET Core Web API, C#, Angular 20, Spartan UI, Tailwind CSS v4, Node.js 20 for the frontend build, Nginx, Docker Compose, SQLite, xUnit, and strict TypeScript.

**Spec:** docs/superpowers/specs/2026-08-30-auth-app-design.md

## Global Constraints

- The repository must contain backend/ and frontend/ as the two application roots.
- The repository root must contain compose.yaml, .env.example, README.md, and .gitignore.
- The complete application must be startable with docker compose up from the repository root.
- The evaluator must not need local .NET, Node.js, Angular CLI, or SQLite installations.
- The backend must use .NET/C#, and the frontend must use Angular.
- The backend architecture must preserve API, Application, Domain, and Infrastructure boundaries.
- SQLite must be persisted through a Docker volume mounted at /app/data.
- No social login or external authentication provider is part of the application.
- Environment values shown in the UI are informational and must never control security behavior.
- Every task ends with a focused test/build check and a focused Git commit.

---

### Task 1: Scaffold the backend solution and project boundaries

**Files:**

- Create: backend/AuthApp.sln
- Create: backend/src/AuthApp.Api/AuthApp.Api.csproj
- Create: backend/src/AuthApp.Api/Program.cs
- Create: backend/src/AuthApp.Api/Properties/launchSettings.json
- Create: backend/src/AuthApp.Application/AuthApp.Application.csproj
- Create: backend/src/AuthApp.Domain/AuthApp.Domain.csproj
- Create: backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj
- Create: backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj
- Create: backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj

**Responsibilities:**

- AuthApp.Api owns HTTP composition and the initial health endpoint.
- AuthApp.Application owns future use cases and application errors.
- AuthApp.Domain owns future domain entities and invariants.
- AuthApp.Infrastructure owns future EF Core, SQLite, hashing, and JWT adapters.
- Unit and integration test projects provide the test boundaries required by later plans.

**Interfaces:**

- Produces an API process listening on port 8080 inside its container.
- Produces GET /health returning HTTP 200 and a small JSON status response.
- Produces a solution that builds without feature-specific persistence or authentication code.

- [ ] **Step 1: Generate the solution and projects**

Run from the repository root:

~~~powershell
dotnet new sln -n AuthApp -o backend
dotnet new webapi -n AuthApp.Api -o backend/src/AuthApp.Api --framework net8.0 --use-controllers --no-https
dotnet new classlib -n AuthApp.Application -o backend/src/AuthApp.Application --framework net8.0
dotnet new classlib -n AuthApp.Domain -o backend/src/AuthApp.Domain --framework net8.0
dotnet new classlib -n AuthApp.Infrastructure -o backend/src/AuthApp.Infrastructure --framework net8.0
dotnet new xunit -n AuthApp.UnitTests -o backend/tests/AuthApp.UnitTests --framework net8.0
dotnet new xunit -n AuthApp.IntegrationTests -o backend/tests/AuthApp.IntegrationTests --framework net8.0
dotnet sln backend/AuthApp.sln add backend/src/AuthApp.Api/AuthApp.Api.csproj
dotnet sln backend/AuthApp.sln add backend/src/AuthApp.Application/AuthApp.Application.csproj
dotnet sln backend/AuthApp.sln add backend/src/AuthApp.Domain/AuthApp.Domain.csproj
dotnet sln backend/AuthApp.sln add backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj
dotnet sln backend/AuthApp.sln add backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj
dotnet sln backend/AuthApp.sln add backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj
~~~

- [ ] **Step 2: Add project references for the selected dependency direction**

Run:

~~~powershell
dotnet add backend/src/AuthApp.Api/AuthApp.Api.csproj reference backend/src/AuthApp.Application/AuthApp.Application.csproj
dotnet add backend/src/AuthApp.Api/AuthApp.Api.csproj reference backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj
dotnet add backend/src/AuthApp.Application/AuthApp.Application.csproj reference backend/src/AuthApp.Domain/AuthApp.Domain.csproj
dotnet add backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj reference backend/src/AuthApp.Application/AuthApp.Application.csproj
dotnet add backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj reference backend/src/AuthApp.Domain/AuthApp.Domain.csproj
dotnet add backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj reference backend/src/AuthApp.Application/AuthApp.Application.csproj
dotnet add backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj reference backend/src/AuthApp.Domain/AuthApp.Domain.csproj
dotnet add backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj reference backend/src/AuthApp.Api/AuthApp.Api.csproj
~~~

The API may compose Infrastructure, while Application and Domain remain independent of HTTP and EF Core.

- [ ] **Step 3: Replace the template endpoint with the foundation health endpoint**

backend/src/AuthApp.Api/Program.cs must configure JSON APIs and map this endpoint:

~~~csharp
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
~~~

Remove the template weather endpoint, weather model, and related template test. Keep the API process listening on the 8080 environment port used by the container.

- [ ] **Step 4: Add a failing health test, then make it pass**

Add backend/tests/AuthApp.IntegrationTests/HealthEndpointTests.cs. The test starts the API test host and asserts that GET /health returns 200 and { "status": "ok" }. Use the framework test host and an in-memory test configuration; do not introduce the production SQLite database in this foundation task.

Run:

~~~powershell
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --no-restore
~~~

Expected after implementation: PASS.

- [ ] **Step 5: Build and commit the backend foundation**

Run:

~~~powershell
dotnet build backend/AuthApp.sln
dotnet test backend/AuthApp.sln
~~~

Commit:

~~~powershell
git add backend
git commit -m "chore: scaffold backend solution boundaries"
~~~

---

### Task 2: Scaffold the Angular frontend application

**Files:**

- Create: frontend/angular.json
- Create: frontend/package.json
- Create: frontend/package-lock.json
- Create: frontend/tsconfig.json
- Create: frontend/src/main.ts
- Create: frontend/src/app/app.config.ts
- Create: frontend/src/app/app.routes.ts
- Create: frontend/src/app/app.component.ts
- Create: frontend/src/styles.css
- Create: frontend/components.json
- Create: frontend/src/app/core/
- Create: frontend/src/app/features/

**Responsibilities:**

- Establish a strict standalone Angular application.
- Establish Spartan UI and Tailwind CSS v4 with only the components needed by the application.
- Reserve clear feature boundaries for auth, dashboard, and profile.
- Provide a minimal shell that can be served by Nginx before product features are added.

**Interfaces:**

- Produces a production build under frontend/dist/.
- Produces a root route that renders a foundation page with the UI environment label.
- Does not implement login, registration, token storage, or route protection in this task.

- [ ] **Step 1: Generate the strict standalone application**

Run:

~~~powershell
npx --yes @angular/cli@20 new auth-app-client --directory frontend --routing --style=css --standalone --strict --skip-git --skip-tests=false
~~~

- [ ] **Step 2: Install and initialize the Angular visual system**

Run from the frontend directory:

~~~powershell
npm install @spartan-ng/brain @angular/cdk
npm install --save-dev @spartan-ng/cli tailwindcss @tailwindcss/postcss
npx ng g @spartan-ng/cli:init
npx ng g @spartan-ng/cli:ui-theme
npx ng g @spartan-ng/cli:ui button input field card alert spinner
~~~

Confirm that Tailwind CSS v4 is imported by frontend/src/styles.css, that the Spartan theme is configured, and that the generated styled components live in the repository rather than being consumed as an opaque UI bundle.

- [ ] **Step 3: Create the feature and core directories**

Create these directories and add a short responsibility comment to each initial barrel or placeholder file:

~~~text
frontend/src/app/core/
frontend/src/app/core/config/
frontend/src/app/core/http/
frontend/src/app/core/auth/
frontend/src/app/features/auth/
frontend/src/app/features/dashboard/
frontend/src/app/features/profile/
frontend/src/app/shared/
~~~

Do not add authentication behavior in this task; the directories establish the boundaries used by later plans.

- [ ] **Step 4: Add the foundation page and environment label**

The root component must render a simple foundation page and read a compile-time UI_ENVIRONMENT_LABEL value. The default local value is dev; the UI must display a disclaimer that the label is informational only and does not control security.

The label must not contain secrets and must not be used in guards, interceptors, token handling, or backend authorization.

- [ ] **Step 5: Run the frontend build and tests**

Run:

~~~powershell
npm --prefix frontend ci
npm --prefix frontend run build
npm --prefix frontend test -- --watch=false
~~~

Expected after implementation: build succeeds and the generated tests pass.

- [ ] **Step 6: Commit the frontend foundation**

~~~powershell
git add frontend
git commit -m "chore: scaffold Angular frontend"
~~~

---

### Task 3: Add Dockerfiles, Nginx proxying, and root Compose configuration

**Files:**

- Create: backend/Dockerfile
- Create: frontend/Dockerfile
- Create: frontend/nginx.conf
- Create: compose.yaml
- Create: backend/.dockerignore
- Create: frontend/.dockerignore
- Create: .env.example

**Responsibilities:**

- Build the backend and frontend inside containers.
- Serve the Angular static build through Nginx.
- Proxy /api calls to the backend service.
- Mount the SQLite data volume at /app/data.
- Make the root docker compose up command the only required startup command.

**Interfaces:**

- Frontend host URL: http://localhost:8080.
- Backend internal URL: http://backend:8080.
- Backend health URL from Compose: http://backend:8080/health.
- API browser path: /api.
- SQLite path inside backend: /app/data/auth.db.

- [ ] **Step 1: Create the backend multi-stage Dockerfile**

Use the .NET 8 SDK image to restore, build, and publish, then use the ASP.NET 8 runtime image to run the API. Set ASPNETCORE_URLS=http://+:8080, create /app/data, expose 8080, and run the published AuthApp.Api.dll.

- [ ] **Step 2: Create the frontend multi-stage Dockerfile**

Use a Node 20 build stage to run npm ci and the production Angular build. Use an Nginx runtime stage to copy the generated frontend/dist/auth-app-client/browser output into /usr/share/nginx/html and copy nginx.conf into the Nginx configuration directory.

- [ ] **Step 3: Configure Nginx for SPA fallback and API proxying**

frontend/nginx.conf must:

- Serve static assets from /usr/share/nginx/html.
- Fall back to index.html for Angular routes.
- Proxy /api/ to http://backend:8080/api/.
- Proxy /health to http://backend:8080/health for container diagnostics.

- [ ] **Step 4: Create compose.yaml**

The Compose file must define backend and frontend services and a named sqlite-data volume. The backend must include a healthcheck for /health; the frontend must depend on the backend health condition. The frontend publishes host port 8080; the backend remains internal unless a debugging port is explicitly configured.

The Compose file must use environment variables for JWT settings and database path without including real secrets. The foundation may carry JWT settings before authentication is implemented, but those settings must be validated when the authentication plan is implemented.

- [ ] **Step 5: Document safe environment values in .env.example**

Include these non-secret names:

~~~text
UI_ENVIRONMENT_LABEL=dev
UI_SHOW_AUTH_DIAGNOSTICS=false
JWT__ISSUER=auth-app
JWT__AUDIENCE=auth-app-client
JWT__EXPIRATION_MINUTES=30
JWT__SIGNING_KEY=replace-with-a-local-development-secret
ConnectionStrings__Default=Data Source=/app/data/auth.db
~~~

The example signing key is documentation text only and must be replaced locally. No production credentials belong in the repository.

- [ ] **Step 6: Validate the Compose configuration**

When Docker is available, run:

~~~powershell
docker compose config
docker compose up --build
~~~

Verify http://localhost:8080 serves the Angular foundation page and http://localhost:8080/health returns the backend health response through Nginx. Stop with Ctrl+C; do not remove the named volume during this foundation check.

The current development environment does not expose Docker, so this validation must be repeated in the client or CI environment before claiming Docker success.

- [ ] **Step 7: Commit the container foundation**

~~~powershell
git add backend/Dockerfile backend/.dockerignore frontend/Dockerfile frontend/.dockerignore frontend/nginx.conf compose.yaml .env.example
git commit -m "chore: add Docker Compose project foundation"
~~~

---

### Task 4: Add foundation documentation and validation commands

**Files:**

- Create: README.md
- Modify: docs/superpowers/specs/2026-08-30-auth-app-design.md
- Create: docs/superpowers/decisions/0005-project-foundation.md

**Responsibilities:**

- Explain how to start and stop the foundation.
- Record the chosen .NET/Angular container versions and root layout.
- State that social login is intentionally not supported.
- Record Docker availability as a validation prerequisite, not an application dependency.

- [ ] **Step 1: Write the foundation README**

The README must include:

- Project purpose.
- Technology stack.
- Spartan UI and Tailwind CSS usage, including the fact that styled components are owned in the repository.
- Root directory layout.
- Required Docker installation.
- docker compose up startup command.
- Frontend URL http://localhost:8080.
- docker compose down shutdown command.
- docker compose down -v command for removing local SQLite data.
- Current foundation status and the planned feature order.
- Explicit statement that authentication is email/password plus first-party JWT; social logins are not supported.

- [ ] **Step 2: Add the project-foundation ADR**

Record the decision to use two application roots, Docker Compose with two services, Nginx API proxying, .NET 8, Angular 20, Spartan UI, Tailwind CSS v4, and SQLite volume persistence. Explain that the backend is the only component that will access SQLite.

- [ ] **Step 3: Update the SDD design status**

Add a short implementation-status note to the design document identifying the foundation plan and its expected commits. Do not alter approved product scope while implementing scaffolding.

- [ ] **Step 4: Run documentation validation**

Run:

~~~powershell
git diff --check
rg -n -i "unresolved|decision pending|not specified" README.md docs/superpowers
~~~

Expected result: git diff --check is clean and the review search returns no unresolved planning markers.

- [ ] **Step 5: Commit foundation documentation**

~~~powershell
git add README.md docs/superpowers/specs/2026-08-30-auth-app-design.md docs/superpowers/decisions/0005-project-foundation.md
git commit -m "docs: describe project foundation and startup"
~~~

## Coverage and handoff

This plan covers only the project foundation. The following requirements are intentionally implemented by later feature plans:

- Registration and registration validation.
- First-party JWT issuance and validation.
- Bearer-token storage, interceptor, route guard, and logout.
- Dashboard and profile update flows.
- EF Core model, migrations, password hashing, and reusable exceptions.
- Backend integration tests for authentication/profile behavior.
- Frontend feature tests and the complete Docker smoke test.

After this plan is approved and executed, the next plan should be 2026-08-30-registration.md. It must start from the latest main commit and add the registration slice without mixing authentication or profile behavior into it.
