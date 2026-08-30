# Registration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement the anonymous user-registration vertical slice with SQLite persistence, safe password hashing, a stable API contract, and an Angular registration form.

**Architecture:** Keep the existing modular monolith boundaries. The application layer owns the registration use case and ports, the domain owns user invariants, infrastructure owns EF Core/SQLite and the platform password hasher, and the API maps the use case to HTTP. Angular owns form validation and presentation while sending the same request to `/api/auth/register`.

**Tech Stack:** .NET 8, ASP.NET Core Web API, C# nullable reference types, EF Core 8 SQLite, ASP.NET Core password hashing, xUnit, Angular 21 standalone components, reactive forms, HttpClient testing, Spartan UI, Tailwind CSS v4, and ChromeHeadless.

**Spec:** `docs/superpowers/specs/2026-08-30-registration-design.md`

## Global Constraints

- The repository must preserve `backend/` and `frontend/` as the two application roots.
- The server is authoritative for validation; Angular mirrors the rules for immediate feedback.
- Name is required after trimming and must contain 3 to 100 characters.
- Email is required, valid, trimmed, and at most 254 characters.
- Password is required and must contain at least 6 characters.
- Password confirmation must exactly match the password and is never persisted.
- Email uniqueness is case-insensitive and enforced by both application lookup and a database unique index.
- Passwords and password hashes must never appear in API responses, logs, or client state.
- `POST /api/auth/register` returns `201 Created` with only `id`, `name`, and `email`.
- Validation failures return `400` with code `validation_error` and field-level errors.
- Duplicate emails return `409` with code `email_already_registered`.
- The SQLite database uses `ConnectionStrings:Default`, with the Compose path `/app/data/auth.db`.
- EF Core migrations are checked into `backend/src/AuthApp.Infrastructure/Persistence/Migrations/` and applied during API startup.
- This feature does not add login, JWT issuance, refresh tokens, revocation, route guards, dashboard behavior, profile editing, or social login.
- Every production behavior is preceded by a failing automated test and every task ends with a focused commit.

---

### Task 1: Define the registration domain and application behavior

**Files:**

- Create: `backend/src/AuthApp.Domain/Users/User.cs`
- Create: `backend/src/AuthApp.Application/Common/Abstractions/Persistence/IUserRepository.cs`
- Create: `backend/src/AuthApp.Application/Common/Abstractions/Security/IPasswordHasher.cs`
- Create: `backend/src/AuthApp.Application/Common/Errors/AppException.cs`
- Create: `backend/src/AuthApp.Application/Common/Errors/ValidationException.cs`
- Create: `backend/src/AuthApp.Application/Common/Errors/ConflictException.cs`
- Create: `backend/src/AuthApp.Application/Features/Auth/Register/RegisterUserCommand.cs`
- Create: `backend/src/AuthApp.Application/Features/Auth/Register/RegisterUserResult.cs`
- Create: `backend/src/AuthApp.Application/Features/Auth/Register/RegisterUserHandler.cs`
- Create: `backend/tests/AuthApp.UnitTests/Features/Auth/Register/RegisterUserHandlerTests.cs`

**Interfaces:**

- Consumes: `IUserRepository.ExistsByNormalizedEmailAsync`, `IUserRepository.AddAsync`, and `IPasswordHasher.Hash`.
- Produces: `RegisterUserHandler.HandleAsync(RegisterUserCommand, CancellationToken)` returning `RegisterUserResult`.
- Produces: `ValidationException.Code == "validation_error"` with `IReadOnlyDictionary<string, string[]> Errors`.
- Produces: `ConflictException.Code == "email_already_registered"` for duplicate normalized emails.

- [ ] **Step 1: Write the failing unit tests**

Create the test fixture with in-memory fakes so the tests exercise the real
handler, domain object, and error types rather than mocking the behavior under
test:

```csharp
using AuthApp.Application.Common.Abstractions.Persistence;
using AuthApp.Application.Common.Abstractions.Security;
using AuthApp.Application.Common.Errors;
using AuthApp.Application.Features.Auth.Register;
using AuthApp.Domain.Users;

namespace AuthApp.UnitTests.Features.Auth.Register;

public sealed class RegisterUserHandlerTests
{
    [Fact]
    public async Task HandleAsync_creates_user_with_trimmed_values_and_hashed_password()
    {
        var repository = new FakeUserRepository();
        var hasher = new FakePasswordHasher();
        var handler = new RegisterUserHandler(repository, hasher);

        var result = await handler.HandleAsync(
            new RegisterUserCommand(
                "  Ada Lovelace  ",
                " Ada@Example.com ",
                "secret123",
                "secret123"),
            CancellationToken.None);

        Assert.Equal("Ada Lovelace", result.Name);
        Assert.Equal("Ada@Example.com", result.Email);
        Assert.Single(repository.Users);
        Assert.Equal("Ada@Example.com", repository.Users[0].Email);
        Assert.Equal("ADA@EXAMPLE.COM", repository.Users[0].NormalizedEmail);
        Assert.Equal("hash:secret123", repository.Users[0].PasswordHash);
        Assert.Equal("secret123", hasher.LastPassword);
    }

    [Theory]
    [InlineData("", "name")]
    [InlineData("ab", "name")]
    [InlineData("   ", "name")]
    [InlineData("not-an-email", "email")]
    [InlineData("", "password")]
    [InlineData("12345", "password")]
    public async Task HandleAsync_rejects_invalid_field(string value, string field)
    {
        var handler = new RegisterUserHandler(new FakeUserRepository(), new FakePasswordHasher());
        var command = new RegisterUserCommand(
            field == "name" ? value : "Ada",
            field == "email" ? value : "ada@example.com",
            field == "password" ? value : "secret123",
            field == "password" ? value : "secret123");

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(command, CancellationToken.None));

        Assert.Equal("validation_error", error.Code);
        Assert.Contains(field, error.Errors.Keys);
    }

    [Fact]
    public async Task HandleAsync_rejects_mismatched_confirmation()
    {
        var handler = new RegisterUserHandler(new FakeUserRepository(), new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand("Ada", "ada@example.com", "secret123", "different"),
                CancellationToken.None));

        Assert.Contains("confirmPassword", error.Errors.Keys);
    }

    [Fact]
    public async Task HandleAsync_rejects_case_insensitive_duplicate_email()
    {
        var repository = new FakeUserRepository { ExistingNormalizedEmail = "ADA@EXAMPLE.COM" };
        var handler = new RegisterUserHandler(repository, new FakePasswordHasher());

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            handler.HandleAsync(
                new RegisterUserCommand("Ada", "ADA@EXAMPLE.COM", "secret123", "secret123"),
                CancellationToken.None));

        Assert.Equal("email_already_registered", error.Code);
        Assert.Empty(repository.Users);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> Users { get; } = [];
        public string? ExistingNormalizedEmail { get; init; }

        public Task<bool> ExistsByNormalizedEmailAsync(
            string normalizedEmail,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                string.Equals(ExistingNormalizedEmail, normalizedEmail, StringComparison.Ordinal));

        public Task AddAsync(User user, CancellationToken cancellationToken)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string? LastPassword { get; private set; }

        public string Hash(string password)
        {
            LastPassword = password;
            return $"hash:{password}";
        }
    }
}
```

- [ ] **Step 2: Run the unit tests and verify the expected red state**

Run:

```powershell
dotnet test backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj --no-restore
```

Expected: compilation fails because the registration domain, application ports,
exceptions, command, result, and handler do not exist yet. Do not treat missing
types as a passing test; the next step supplies the minimum implementation.

- [ ] **Step 3: Implement the minimum domain and application behavior**

Define these exact contracts:

```csharp
public sealed record RegisterUserCommand(
    string Name,
    string Email,
    string Password,
    string ConfirmPassword);

public sealed record RegisterUserResult(
    Guid Id,
    string Name,
    string Email);

public interface IUserRepository
{
    Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);
}

public interface IPasswordHasher
{
    string Hash(string password);
}
```

Implement `RegisterUserHandler.HandleAsync` in this order:

1. Trim `Name` and `Email`.
2. Collect all validation errors using the exact fields `name`, `email`,
   `password`, and `confirmPassword`.
3. Reject names outside 3 to 100 characters, emails outside 1 to 254
   characters or without a valid email format, passwords shorter than 6
   characters, and mismatched confirmation.
4. Throw `ValidationException` with code `validation_error` if any errors exist.
5. Derive `normalizedEmail = email.ToUpperInvariant()` for lookup and storage.
6. Throw `ConflictException` with code `email_already_registered` when the
   repository reports the normalized email already exists.
7. Hash the password through `IPasswordHasher`, create the aggregate with the
   resulting hash, add the user, and return only `RegisterUserResult`.

`User` must expose `Id`, `Name`, `Email`, `NormalizedEmail`,
`PasswordHash`, `CreatedAtUtc`, and `UpdatedAtUtc`. Its creation method
accepts validated values, sets a server-generated GUID and UTC timestamps, and
rejects empty required values. `AppException` carries `Code` and a safe public
message; `ValidationException` adds the field-error dictionary, and
`ConflictException` represents safe business conflicts.

- [ ] **Step 4: Run the unit tests and verify green**

Run:

```powershell
dotnet test backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj --no-restore
```

Expected: all registration unit tests pass with no production database or HTTP
host involved.

- [ ] **Step 5: Commit the application behavior**

```powershell
git add backend/src/AuthApp.Domain backend/src/AuthApp.Application backend/tests/AuthApp.UnitTests
git commit -m "feat: add registration application behavior"
```

### Task 2: Persist users and expose the registration API

**Files:**

- Modify: `backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj`
- Modify: `backend/src/AuthApp.Api/AuthApp.Api.csproj`
- Modify: `backend/src/AuthApp.Api/Program.cs`
- Create: `backend/src/AuthApp.Infrastructure/Persistence/AuthDbContext.cs`
- Create: `backend/src/AuthApp.Infrastructure/Persistence/UserConfiguration.cs`
- Create: `backend/src/AuthApp.Infrastructure/Persistence/SqliteUserRepository.cs`
- Create: `backend/src/AuthApp.Infrastructure/Security/PlatformPasswordHasher.cs`
- Create: `backend/src/AuthApp.Infrastructure/DependencyInjection.cs`
- Create: `backend/src/AuthApp.Infrastructure/Persistence/Migrations/` generated by EF Core
- Create: `backend/src/AuthApp.Api/Controllers/AuthController.cs`
- Create: `backend/src/AuthApp.Api/Contracts/Auth/RegisterRequest.cs`
- Create: `backend/src/AuthApp.Api/Contracts/Auth/RegisterResponse.cs`
- Create: `backend/src/AuthApp.Api/Errors/GlobalExceptionHandler.cs`
- Modify: `backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj`
- Create: `backend/tests/AuthApp.IntegrationTests/RegistrationEndpointTests.cs`

**Interfaces:**

- Consumes: `RegisterUserHandler`, `IUserRepository`, `IPasswordHasher`, and `ConnectionStrings:Default`.
- Produces: `POST /api/auth/register` with the exact request/response/error contracts from the specification.
- Produces: a `Users` table with a unique `NormalizedEmail` index and an EF Core migration.
- Produces: `AddInfrastructure(this IServiceCollection, IConfiguration)` for API composition.

- [ ] **Step 1: Add the required persistence and test packages**

Add EF Core SQLite and design packages at version `8.0.11` to Infrastructure,
add `Microsoft.Extensions.Identity.Core` version `8.0.11` for the platform
password hasher adapter, and add `Microsoft.Data.Sqlite` version `8.0.11` to
the integration test project. Keep the existing .NET and test package versions
unchanged. Restore with:

```powershell
dotnet restore backend/AuthApp.sln
```

- [ ] **Step 2: Write failing integration tests for the HTTP contract**

Create a factory that gives each test class a unique SQLite file through
`ConnectionStrings:Default` and deletes it on disposal. The first test must
assert persistence by submitting the same email a second time:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace AuthApp.IntegrationTests;

public sealed class RegistrationEndpointTests : IClassFixture<RegistrationApiFactory>
{
    private readonly HttpClient _client;

    public RegistrationEndpointTests(RegistrationApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Register_returns_created_minimal_user_and_persists_email()
    {
        var request = new
        {
            name = "Ada Lovelace",
            email = "ada@example.com",
            password = "secret123",
            confirmPassword = "secret123"
        };

        var response = await _client.PostAsJsonAsync("/api/auth/register", request);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(body.TryGetProperty("id", out _));
        Assert.Equal("Ada Lovelace", body.GetProperty("name").GetString());
        Assert.Equal("ada@example.com", body.GetProperty("email").GetString());
        Assert.False(body.TryGetProperty("password", out _));
        Assert.False(body.TryGetProperty("passwordHash", out _));
        Assert.False(body.TryGetProperty("normalizedEmail", out _));

        var duplicate = await _client.PostAsJsonAsync("/api/auth/register", request);
        var duplicateBody = await duplicate.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("email_already_registered", duplicateBody.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Register_returns_field_errors_for_invalid_input()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "ab",
                email = "invalid",
                password = "12345",
                confirmPassword = "different"
            });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("name", out _));
        Assert.True(body.GetProperty("errors").TryGetProperty("email", out _));
        Assert.True(body.GetProperty("errors").TryGetProperty("password", out _));
        Assert.True(body.GetProperty("errors").TryGetProperty("confirmPassword", out _));
    }

    [Fact]
    public async Task Register_treats_email_casing_as_duplicate()
    {
        await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "Ada Lovelace",
                email = "ada@example.com",
                password = "secret123",
                confirmPassword = "secret123"
            });

        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                name = "Another Ada",
                email = "ADA@EXAMPLE.COM",
                password = "secret123",
                confirmPassword = "secret123"
            });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}

public sealed class RegistrationApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"auth-app-registration-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = $"Data Source={_databasePath}"
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }
}
```

- [ ] **Step 3: Run the integration tests and verify the expected red state**

Run:

```powershell
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --no-restore
```

Expected: the new tests fail because the registration route, database
composition, migrations, and error handler do not exist yet. The existing
`GET /health` test must remain passing once the implementation is added.

- [ ] **Step 4: Implement the SQLite persistence boundary**

Create `AuthDbContext` and configure `User` with these exact limits:

```csharp
builder.Property(user => user.Name).HasMaxLength(100).IsRequired();
builder.Property(user => user.Email).HasMaxLength(254).IsRequired();
builder.Property(user => user.NormalizedEmail).HasMaxLength(254).IsRequired();
builder.HasIndex(user => user.NormalizedEmail).IsUnique();
builder.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
builder.Property(user => user.CreatedAtUtc).IsRequired();
builder.Property(user => user.UpdatedAtUtc).IsRequired();
```

Implement `SqliteUserRepository` using EF Core. It must perform the normalized
email lookup and translate a `DbUpdateException` caused by the unique index to
`ConflictException("email_already_registered", "Email is already registered.")`.
Implement `PlatformPasswordHasher` with `PasswordHasher<User>` from
`Microsoft.AspNetCore.Identity` and return
`HashPassword(new object(), password)` through a `PasswordHasher<object>`.

- [ ] **Step 5: Generate and check in the EF Core migration**

Add the EF Core design package to Infrastructure and generate the migration:

```powershell
dotnet ef migrations add CreateUsers `
  --project backend/src/AuthApp.Infrastructure/AuthApp.Infrastructure.csproj `
  --startup-project backend/src/AuthApp.Api/AuthApp.Api.csproj `
  --output-dir Persistence/Migrations
```

The generated migration must create the `Users` table and the unique
`NormalizedEmail` index. Review the generated SQL model before committing; do
not add a database file to the repository.

- [ ] **Step 6: Implement API composition, migration startup, and error mapping**

Register Infrastructure in `Program.cs`, configure SQLite from
`ConnectionStrings:Default`, and apply pending migrations inside a startup
service scope:

```csharp
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<RegisterUserHandler>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    database.Database.Migrate();
}
```

Add `AuthController` with `[ApiController]`, `[Route("api/auth")]`, and a
`[HttpPost("register")]` action that accepts `RegisterRequest`, invokes the
handler, and returns `Created` with `RegisterResponse`. Keep request and
response records separate:

```csharp
public sealed record RegisterRequest(
    string Name,
    string Email,
    string Password,
    string ConfirmPassword);

public sealed record RegisterResponse(
    Guid Id,
    string Name,
    string Email);
```

Register `GlobalExceptionHandler` with
`AddExceptionHandler<GlobalExceptionHandler>()` and call `UseExceptionHandler()`
before controller mapping. It must map `ValidationException` to `400`,
`ConflictException` to `409`, and unexpected exceptions to a safe `500` response
with a trace ID. The response JSON must include `code` and may include `errors`,
but must exclude exception details, SQL data, hashes, and passwords.

- [ ] **Step 7: Run all backend tests and verify green**

Run:

```powershell
dotnet build backend/AuthApp.sln
dotnet test backend/AuthApp.sln
```

Expected: the health test, all registration integration tests, and all
registration unit tests pass. The UnitTests project may report no tests only if
its registration test assembly is not discovered; in that case fix discovery
before committing rather than accepting a false green result.

- [ ] **Step 8: Commit the backend registration slice**

```powershell
git add backend
git commit -m "feat: persist users and expose registration API"
```

### Task 3: Define the Angular registration behavior with failing tests

**Files:**

- Create: `frontend/src/app/core/http/api-error-response.ts`
- Create: `frontend/src/app/features/auth/register/register.service.spec.ts`
- Create: `frontend/src/app/features/auth/register/register.component.spec.ts`
- Modify: `frontend/src/app/app.spec.ts`

**Interfaces:**

- Consumes: `POST /api/auth/register` and the backend response/error contract.
- Produces: `RegisterService.register(request)` returning `Observable<RegisterResponse>`.
- Produces: route `/register` rendering the registration component.

- [ ] **Step 1: Add the client error type and HTTP provider setup**

Define the exact client shapes. This file is a type-only contract and must not
contain API calls or token behavior:

```typescript
export interface RegisterRequest {
  name: string;
  email: string;
  password: string;
  confirmPassword: string;
}

export interface RegisterResponse {
  id: string;
  name: string;
  email: string;
}

export interface ApiErrorResponse {
  code?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
}
```

- [ ] **Step 2: Write the failing service and component tests**

The service test must assert the exact URL and request payload using Angular’s
HTTP testing controller:

```typescript
it('posts registration data to the auth endpoint', () => {
  const request = {
    name: 'Ada Lovelace',
    email: 'ada@example.com',
    password: 'secret123',
    confirmPassword: 'secret123',
  };

  service.register(request).subscribe();

  const httpRequest = httpTesting.expectOne('/api/auth/register');
  expect(httpRequest.request.method).toBe('POST');
  expect(httpRequest.request.body).toEqual(request);
  httpRequest.flush(
    { id: 'id', name: 'Ada Lovelace', email: 'ada@example.com' },
    { status: 201, statusText: 'Created' },
  );
});
```

The component tests must assert that invalid forms do not issue HTTP requests,
that password mismatch is invalid, and that a valid form submits once. Import
the component and `provideHttpClientTesting()` through the standalone TestBed.
Update the existing shell test to assert that the environment label remains
visible and that the foundation-only copy (`Project foundation`) is no longer
rendered once the root shell becomes a routed layout.

- [ ] **Step 3: Run the Angular tests and verify the expected red state**

Run:

```powershell
npm.cmd test --prefix frontend -- --watch=false --browsers=ChromeHeadless
```

Expected: the new tests fail because the service and registration component do
not exist. The two foundation tests must continue to pass after the new tests
are added.

- [ ] **Step 4: Commit the failing frontend contract tests**

```powershell
git add frontend/src/app/core/http frontend/src/app/app.config.ts frontend/src/app/app.routes.ts frontend/src/app/features/auth/register
git commit -m "test: define registration frontend behavior"
```

### Task 4: Implement the Angular registration form

**Files:**

- Create: `frontend/src/app/features/auth/register/register.service.ts`
- Create: `frontend/src/app/features/auth/register/register.component.ts`
- Create: `frontend/src/app/features/auth/register/register.component.html`
- Create: `frontend/src/app/features/auth/register/register.component.css`
- Modify: `frontend/src/app/app.config.ts`
- Modify: `frontend/src/app/app.routes.ts`
- Modify: `frontend/src/app/app.html`

**Interfaces:**

- Consumes: `RegisterRequest`, `RegisterResponse`, `ApiErrorResponse`, and the repository-owned Spartan UI imports.
- Produces: `RegisterService.register(request: RegisterRequest): Observable<RegisterResponse>`.
- Produces: `RegisterComponent` with a reactive form and a success state.

- [ ] **Step 1: Implement the HTTP service**

Create the injectable service with this behavior:

```typescript
@Injectable({ providedIn: 'root' })
export class RegisterService {
  private readonly http = inject(HttpClient);

  register(request: RegisterRequest): Observable<RegisterResponse> {
    return this.http.post<RegisterResponse>('/api/auth/register', request);
  }
}
```

- [ ] **Step 2: Implement form validation and submission state**

Create a standalone component with controls named `name`, `email`,
`password`, and `confirmPassword`. Use `Validators.required`,
`Validators.minLength(3)`, and `Validators.maxLength(100)` for name;
`Validators.required`, `Validators.email`, and `Validators.maxLength(254)`
for email; and `Validators.required` and `Validators.minLength(6)` for the
password. Add a form-level validator that sets `passwordMismatch` when the
two password values differ.

On submit:

1. Mark all controls touched.
2. Stop if the form is invalid or a request is already pending.
3. Set `isSubmitting = true` and clear the previous API error.
4. Send trimmed name/email and the password fields through `RegisterService`.
5. On success, set `isSuccess = true`, preserve the returned minimal user,
   and clear the form without storing credentials.
6. On `400`, map `ApiErrorResponse.errors` to the matching control’s server
   errors.
7. On `409`, display `Email is already registered.`.
8. On all other failures, display `Registration could not be completed. Try again.`.
9. Set `isSubmitting = false` in `finalize`.

- [ ] **Step 3: Implement the Spartan UI template and route**

Render a centered registration card using the existing repository-owned
Spartan components. Each input must have an accessible label, `autocomplete`
attribute, and an error element connected through `aria-describedby`. The
submit button must expose its disabled/loading state. Render only safe copy;
never display a password value or raw server exception.

Add these routes:

```typescript
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'register' },
  {
    path: 'register',
    loadComponent: () =>
      import('./features/auth/register/register.component').then(
        ({ RegisterComponent }) => RegisterComponent,
      ),
  },
];
```

Add `provideHttpClient()` to `app.config.ts`; do not add an interceptor or any
token-related provider in this feature.

Replace the foundation-only body in `app.html` with the shared routed shell:

```html
<div class="min-h-screen bg-muted/40">
  <header class="border-b bg-background">
    <div class="mx-auto flex max-w-6xl items-center justify-between px-6 py-4">
      <a class="text-lg font-semibold tracking-tight" href="/">Auth App</a>
      <span class="rounded-full border bg-muted px-3 py-1 text-xs font-medium text-muted-foreground">
        Environment: {{ environmentName }}
      </span>
    </div>
  </header>

  <main class="mx-auto max-w-6xl px-6 py-10">
    <router-outlet />
  </main>
</div>
```

Keep the existing environment label and add the explicit disclaimer
`This label is informational only.`. The successful registration state must
render a plain anchor with `href="/login"` and text `Continue to login`; the
next feature will add that route. This branch must not implement login behavior
or a token flow.

- [ ] **Step 4: Run the frontend tests and verify green**

Run:

```powershell
npm.cmd test --prefix frontend -- --watch=false --browsers=ChromeHeadless
```

Expected: all registration tests and both foundation tests pass. Verify that
there are no unhandled HTTP requests in the HTTP testing controller.

- [ ] **Step 5: Run the frontend production build**

Run:

```powershell
npm.cmd run build --prefix frontend
```

Expected: Angular compiles the registration route and Spartan components
without template, strict-TypeScript, or style errors.

- [ ] **Step 6: Commit the frontend registration slice**

```powershell
git add frontend/src/app
git commit -m "feat: add registration form"
```

### Task 5: Final feature verification and documentation

**Files:**

- Modify: `README.md`
- Modify: `frontend/src/app/features/auth/README.md`

**Interfaces:**

- Consumes: the completed backend and frontend registration slices.
- Produces: reproducible local validation instructions and a clean feature branch.

- [ ] **Step 1: Document the available registration route and API**

Add to the relevant README files:

- Browser route: `/register`.
- API route: `POST /api/auth/register`.
- Required local startup commands already defined at the root.
- Registration does not log the user in; JWT is a later feature slice.
- Passwords and hashes are not returned or stored in the browser.

- [ ] **Step 2: Run the complete verification matrix**

Run from the feature worktree:

```powershell
dotnet build backend/AuthApp.sln
dotnet test backend/AuthApp.sln
npm.cmd run build --prefix frontend
npm.cmd test --prefix frontend -- --watch=false --browsers=ChromeHeadless
git diff --check
git status --short --branch
```

Expected: all backend and frontend tests pass, the frontend build succeeds,
`git diff --check` is clean, and only intended committed files are present.

- [ ] **Step 3: Commit the feature documentation**

```powershell
git add README.md frontend/src/app/features/auth/README.md
git commit -m "docs: document registration flow"
```

## Plan self-review

- Spec coverage: the plan covers the registration route, validation, trimming,
  normalized-email uniqueness, race-safe database constraint handling, safe
  response fields, password hashing, SQLite migration, Angular form behavior,
  API errors, automated tests, and operational verification.
- Scope: login/JWT/session behavior, dashboard, profile, Docker smoke validation,
  and social login remain outside this feature plan.
- Type consistency: `RegisterUserCommand`, `RegisterUserResult`,
  `IUserRepository`, `IPasswordHasher`, `RegisterRequest`,
  `RegisterResponse`, and `ApiErrorResponse` are defined before their
  consumers.
- Placeholder scan: no `TODO`, `TBD`, or unspecified implementation step is
  required. EF Core migration filenames are generated by the tool in the
  explicitly named `Persistence/Migrations` directory.

After this plan is executed and reviewed, the branch can be merged into
`main`. The next feature branch should implement first-party JWT login and
session handling from the updated main branch.
