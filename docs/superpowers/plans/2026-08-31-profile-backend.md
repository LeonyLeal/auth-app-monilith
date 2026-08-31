# User Profile Backend Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add authenticated `GET /api/users/me` and `PUT /api/users/me` behavior for reading and updating the current user's name, email, and optional password change.

**Architecture:** Keep the existing modular-monolith boundaries. Application handlers validate and orchestrate profile operations, the domain `User` aggregate applies the state change, Infrastructure persists it through the existing SQLite repository and unique index, and `UsersController` maps the handlers to HTTP without changing the existing auth session endpoints.

**Tech Stack:** .NET 8, ASP.NET Core MVC and Bearer authentication, existing Application/Domain/Infrastructure projects, EF Core 8.0.11, SQLite, ASP.NET Core Identity password hashing, xUnit, and the existing WebApplicationFactory integration test setup.

**Spec:** docs/superpowers/specs/2026-08-31-profile-design.md

## Global Constraints

- Preserve the dependency direction `AuthApp.Api -> AuthApp.Application -> AuthApp.Domain`; `AuthApp.Infrastructure` implements application ports.
- Use `/api/users/me` for profile GET and PUT; preserve `/api/auth/me`, login, refresh, logout, and their response contracts.
- Return only `id`, `name`, and `email`; never return passwords, password hashes, normalized email, tokens, or persistence timestamps.
- Normalize email with `Trim().ToUpperInvariant()` and preserve the existing unique `Users.NormalizedEmail` index.
- Invalid current passwords map to `401 invalid_credentials`; missing users from a valid subject map to `401 invalid_session`.
- A failed validation, authentication, conflict, or persistence operation must leave the user row unchanged.
- Use the existing platform password hasher and generic application exception model.
- No database migration is expected because profile fields and the unique normalized-email index already exist.
- Write failing tests before production code and use focused commits.
- Do not add social login, roles, password reset, session-wide password revocation, generated databases, secrets, or unrelated refactors.

---

### Task 1: Define failing profile application tests

**Files:**
- Create: `backend/tests/AuthApp.UnitTests/Features/Profile/ProfileHandlerTests.cs`
- Test: `backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj`

**Interfaces:**
- Consumes the existing `IUserRepository`, `IPasswordHasher`, `User`, and application error types.
- Produces executable expectations for `GetProfileHandler`, `UpdateProfileHandler`, `ProfileResult`, and `UpdateProfileCommand`.

- [ ] **Step 1: Write retrieval tests**

Add a test with a repository containing a `User.Create("Ada Lovelace", "ada@example.com", "ADA@EXAMPLE.COM", "hash")`. Assert that `GetProfileHandler.HandleAsync(user.Id, ...)` returns exactly the user's ID, name, and email. Add a missing-user test asserting `InvalidSessionException` with code `invalid_session`.

- [ ] **Step 2: Write name/email validation tests**

Create test cases for a two-character name, a blank name, an invalid email, and an email longer than 254 characters. Assert `ValidationException.Errors` uses the keys `name` and `email`, and assert the repository update is not called.

- [ ] **Step 3: Write password-group tests**

Use this exact command in the tests:

```csharp
new UpdateProfileCommand(
    user.Id,
    "Ada Lovelace",
    "ada@example.com",
    currentPassword: "",
    newPassword: "newsecret123",
    confirmNewPassword: "newsecret123")
```

Assert that any incomplete password group returns field errors for the missing fields. Assert that a name/email-only update does not call `Verify` or `Hash`.

- [ ] **Step 4: Write password and conflict tests**

Add tests asserting that a valid password change calls `Verify("secret123", "hash")`, calls `Hash("newsecret123")`, and persists exactly once. Add a wrong-current-password test asserting `AuthenticationException.Code == "invalid_credentials"` and no update. Add a duplicate-email test with a different user ID asserting `ConflictException.Code == "email_already_registered"` and no update.

- [ ] **Step 5: Run the focused test for red evidence**

Run:

```text
dotnet test backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj --filter FullyQualifiedName~ProfileHandlerTests
```

Expected: compilation failure because the profile handlers and command/result types do not exist yet.

- [ ] **Step 6: Commit the failing contract**

```text
git add backend/tests/AuthApp.UnitTests/Features/Profile/ProfileHandlerTests.cs
git commit -m "test: define profile backend behavior"
```

### Task 2: Implement domain and application profile behavior

**Files:**
- Modify: `backend/src/AuthApp.Domain/Users/User.cs`
- Create: `backend/src/AuthApp.Application/Features/Profile/ProfileResult.cs`
- Create: `backend/src/AuthApp.Application/Features/Profile/GetProfileHandler.cs`
- Create: `backend/src/AuthApp.Application/Features/Profile/UpdateProfileCommand.cs`
- Create: `backend/src/AuthApp.Application/Features/Profile/UpdateProfileHandler.cs`
- Modify: `backend/src/AuthApp.Application/Common/Abstractions/Persistence/IUserRepository.cs`
- Test: `backend/tests/AuthApp.UnitTests/Features/Profile/ProfileHandlerTests.cs`

**Interfaces:**
- Consumes `IUserRepository.GetByIdAsync`, `GetByNormalizedEmailAsync`, `UpdateAsync`, `IPasswordHasher.Verify`, and `Hash`.
- Produces `ProfileResult`, `GetProfileHandler.HandleAsync(Guid, CancellationToken)`, and `UpdateProfileHandler.HandleAsync(UpdateProfileCommand, CancellationToken)`.

- [ ] **Step 1: Add exact application contracts**

Create these records:

```csharp
public sealed record ProfileResult(Guid Id, string Name, string Email);

public sealed record UpdateProfileCommand(
    Guid UserId,
    string Name,
    string Email,
    string? CurrentPassword,
    string? NewPassword,
    string? ConfirmNewPassword);
```

Extend `IUserRepository` with `Task UpdateAsync(User user, CancellationToken cancellationToken);`.

- [ ] **Step 2: Implement `User.UpdateProfile`**

Add `User.UpdateProfile(string name, string email, string normalizedEmail, string? passwordHash, DateTime updatedAtUtc)`. Reject whitespace-only required values with `ArgumentException`, assign the four profile values, assign `PasswordHash` only when `passwordHash` is not null, and set `UpdatedAtUtc` to the supplied UTC value.

- [ ] **Step 3: Implement retrieval**

`GetProfileHandler` loads the user by ID and throws `InvalidSessionException` when the result is null. Return `new ProfileResult(user.Id, user.Name, user.Email)` and do not expose domain persistence fields.

- [ ] **Step 4: Implement validation and update orchestration**

Trim name and email. Apply these exact checks before any repository update: name length 3-100; email length 1-254 and `EmailAddressAttribute.IsValid`; either all password values are empty/null or all three are non-empty; new password length at least 6; confirmation exact match. Build `ValidationException` with keys `name`, `email`, `currentPassword`, `newPassword`, and `confirmNewPassword` as applicable.

After validation, load the current user or throw `InvalidSessionException`. Resolve the normalized email owner with `GetByNormalizedEmailAsync`; if an existing ID differs from `command.UserId`, throw `ConflictException("email_already_registered", "Email is already registered.")`. If a password change is requested and `Verify` returns false, throw `AuthenticationException`. Hash the new password only after verification succeeds. Invoke `UpdateProfile` and then `UpdateAsync`. Use `DateTime.UtcNow` for `updatedAtUtc`.

- [ ] **Step 5: Run unit tests**

```text
dotnet test backend/tests/AuthApp.UnitTests/AuthApp.UnitTests.csproj --filter FullyQualifiedName~ProfileHandlerTests --no-restore
```

Expected: all profile handler tests pass and existing unit tests remain green.

### Task 3: Implement SQLite update persistence

**Files:**
- Modify: `backend/src/AuthApp.Infrastructure/Persistence/SqliteUserRepository.cs`
- Create: `backend/tests/AuthApp.IntegrationTests/ProfilePersistenceTests.cs`

**Interfaces:**
- Consumes the application `IUserRepository.UpdateAsync` contract from Task 2.
- Produces persisted name/email/password updates and race-safe duplicate-email translation.

- [ ] **Step 1: Write persistence tests**

Create an integration test using the existing SQLite test setup. Register two users, load the first, change its name and email through the repository, call `UpdateAsync`, and assert a fresh read contains the changes. Add a test that attempts to update the first user to the second user's normalized email and asserts `ConflictException.Code == "email_already_registered"`.

- [ ] **Step 2: Run persistence tests for red evidence**

```text
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --filter FullyQualifiedName~ProfilePersistenceTests --no-restore
```

Expected: compilation failure because `UpdateAsync` has no implementation and the test file does not yet have the required repository behavior.

- [ ] **Step 3: Implement `UpdateAsync`**

Update the detached `User` entity with `_dbContext.Users.Update(user)`, call `SaveChangesAsync(cancellationToken)`, catch SQLite extended error code 2067 when the message identifies `NormalizedEmail`, and throw the existing `ConflictException` with code `email_already_registered`. Reuse the repository's existing constraint predicate so registration and profile use the same safe mapping.

- [ ] **Step 4: Run persistence and solution tests**

```text
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --filter FullyQualifiedName~ProfilePersistenceTests --no-restore
dotnet test backend/AuthApp.sln --no-restore
```

Expected: profile persistence and all existing backend tests pass. Do not create or commit a SQLite file.

- [ ] **Step 5: Commit persistence behavior**

```text
git add backend/src/AuthApp.Infrastructure/Persistence/SqliteUserRepository.cs backend/tests/AuthApp.IntegrationTests/ProfilePersistenceTests.cs
git commit -m "feat: persist profile updates"
```

### Task 4: Expose the profile HTTP contract

**Files:**
- Create: `backend/src/AuthApp.Api/Contracts/Users/ProfileResponse.cs`
- Create: `backend/src/AuthApp.Api/Contracts/Users/UpdateProfileRequest.cs`
- Create: `backend/src/AuthApp.Api/Controllers/UsersController.cs`
- Modify: `backend/src/AuthApp.Api/Program.cs`
- Create: `backend/tests/AuthApp.IntegrationTests/ProfileEndpointTests.cs`

**Interfaces:**
- Consumes the profile handlers from Task 2 and repository behavior from Task 3.
- Produces authenticated `GET /api/users/me` and `PUT /api/users/me` with stable safe responses.

- [ ] **Step 1: Write failing endpoint tests**

Add integration tests that register and log in a user, call GET with the login Bearer token, and assert status 200 and exactly `id`, `name`, and `email`. Add PUT tests for name/email success, valid password change, invalid current password, duplicate email, and partial password fields. Assert failed PUT requests leave a subsequent GET unchanged. Add an unauthenticated GET and PUT test expecting 401.

- [ ] **Step 2: Run endpoint tests for red evidence**

```text
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --filter FullyQualifiedName~ProfileEndpointTests --no-restore
```

Expected: the new tests fail because `/api/users/me` is not mapped.

- [ ] **Step 3: Add request and response contracts**

Create `ProfileResponse` with `Guid Id`, `string Name`, and `string Email`. Create `UpdateProfileRequest` with nullable `string?` properties `Name`, `Email`, `CurrentPassword`, `NewPassword`, and `ConfirmNewPassword`. The controller maps null required fields to `string.Empty` and passes optional password nulls through to the command.

- [ ] **Step 4: Add the controller and registrations**

Create an `[Authorize]` `UsersController` with `[HttpGet("me")]` and `[HttpPut("me")]`. Parse `JwtRegisteredClaimNames.Sub` as a `Guid`; return `Unauthorized()` when parsing fails. Resolve the appropriate handler through `[FromServices]`, map `ProfileResult` to `ProfileResponse`, and return `Ok`. Register both handlers as scoped services in `Program.cs`.

Do not change `AuthController.MeAsync`; the two endpoints intentionally coexist because `/api/auth/me` is the existing session endpoint and `/api/users/me` is the profile resource contract.

- [ ] **Step 5: Run endpoint and full backend tests**

```text
dotnet test backend/tests/AuthApp.IntegrationTests/AuthApp.IntegrationTests.csproj --filter FullyQualifiedName~ProfileEndpointTests --no-restore
dotnet test backend/AuthApp.sln --no-restore
```

Expected: all profile endpoint tests and all existing backend tests pass. Responses contain no `password`, `passwordHash`, `normalizedEmail`, token, or timestamp properties.

- [ ] **Step 6: Commit the API behavior**

```text
git add backend/src/AuthApp.Api backend/tests/AuthApp.IntegrationTests/ProfileEndpointTests.cs
git commit -m "feat: expose profile endpoints"
```

### Task 5: Review backend contract and verification evidence

**Files:**
- Modify: `docs/superpowers/specs/2026-08-31-profile-design.md` only if implementation evidence exposes a requirement mismatch.
- Create: `docs/superpowers/sdd/2026-08-31-profile/progress.md`

**Interfaces:**
- Consumes the completed backend tests and HTTP contract.
- Produces an evidence record for the frontend plan and the later final review.

- [ ] **Step 1: Run the backend verification matrix**

```text
dotnet test backend/AuthApp.sln --no-restore
git diff --check
```

Expected: all backend unit and integration tests pass and `git diff --check` produces no output.

- [ ] **Step 2: Record the contract evidence**

Write `progress.md` with the executed commands, test counts, endpoint status results, and any environment limitation. Do not record access tokens, refresh-cookie values, passwords, or database files.

- [ ] **Step 3: Commit backend verification documentation**

```text
git add docs/superpowers/sdd/2026-08-31-profile/progress.md docs/superpowers/specs/2026-08-31-profile-design.md
git commit -m "docs: verify profile backend contract"
```

## Backend Plan Self-Review

- Spec coverage: retrieval, validation, password change, duplicate email, safe errors, atomic failure behavior, unchanged auth session, no migration, endpoint coexistence, tests, and verification each have explicit tasks.
- Placeholder scan: no unresolved implementation placeholder is required; migration work is explicitly excluded because the current schema already satisfies the feature.
- Type consistency: `UpdateProfileCommand`, `ProfileResult`, `GetProfileHandler`, `UpdateProfileHandler`, `IUserRepository.UpdateAsync`, `ProfileResponse`, and `UpdateProfileRequest` are defined before later tasks consume them.
- Dependency order: backend contract and tests precede application behavior, persistence, controller exposure, and verification. The frontend plan depends on the completed HTTP contract from Task 4.

## Review remediation

- Add unit coverage for whitespace-only new passwords and enforce the same
  policy as registration in `UpdateProfileHandler`.
- Extend the SQLite uniqueness-race test to verify a failed update leaves the
  original persisted row unchanged.
