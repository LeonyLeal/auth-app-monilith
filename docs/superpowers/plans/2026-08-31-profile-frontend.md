# User Profile Frontend Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add the protected Angular `/profile` screen that reads and updates the authenticated user's minimal profile through `/api/users/me`.

**Architecture:** Keep API calls in a profile feature service, keep the access token and user object in the existing in-memory `AuthSessionService`, and implement the screen as a standalone reactive-form component using the repository-owned Spartan UI imports. The feature consumes the backend contract after `2026-08-31-profile-backend.md` reaches its endpoint-test milestone.

**Tech Stack:** Angular 21 standalone APIs, Angular HttpClient, reactive forms, RxJS, existing auth interceptor and guard, Spartan UI Helm components, Tailwind CSS v4, Jasmine/Karma ChromeHeadless.

**Spec:** docs/superpowers/specs/2026-08-31-profile-design.md

## Global Constraints

- Use `/api/users/me` for profile GET and PUT and relative URLs so Angular proxy and Docker Nginx routing remain valid.
- Use the existing `authGuard`, `authInterceptor`, `AuthUser`, and in-memory `AuthSessionService`; do not add another auth state store.
- Never store access tokens, refresh tokens, or sensitive profile data in localStorage, sessionStorage, query strings, or logs.
- Use Spartan UI components and the existing Tailwind design language for every new screen element.
- Password controls remain blank after load and are cleared after successful save.
- Send only the specified profile request fields and display only safe server errors.
- Prevent duplicate loads/submissions where the component state can control them.
- Write failing tests before production code and use focused commits.
- Do not add theme toggling, social login, new dependencies, or unrelated dashboard refactors.

---

### Task 1: Define frontend models and API service tests

**Files:**
- Create: `frontend/src/app/features/profile/profile.models.ts`
- Create: `frontend/src/app/features/profile/profile-api.service.spec.ts`
- Create: `frontend/src/app/features/profile/profile-api.service.ts`

**Interfaces:**
- Consumes `AuthUser` from `frontend/src/app/core/auth/auth.models.ts` and the backend contract from the profile specification.
- Produces `ProfileApiService.getProfile(): Observable<AuthUser>` and `updateProfile(request: UpdateProfileRequest): Observable<AuthUser>`.

- [ ] **Step 1: Define the request model in the test contract**

Use this exact model:

```typescript
export interface UpdateProfileRequest {
  name: string;
  email: string;
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}
```

The response type is the existing `AuthUser` shape with only `id`, `name`, and `email`.

- [ ] **Step 2: Write HTTP tests**

Configure `provideHttpClient()` and `provideHttpClientTesting()`. Test that `getProfile()` issues `GET /api/users/me` with `withCredentials === true`. Test that `updateProfile()` issues `PUT /api/users/me`, sends the exact request object as JSON, and has `withCredentials === true`. Flush an `AuthUser` response in each test.

- [ ] **Step 3: Run the focused tests for red evidence**

Run from `frontend`:

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/features/profile/profile-api.service.spec.ts'
```

Expected: compilation failure because the profile model and API service do not exist.

- [ ] **Step 4: Implement the small API service**

Use `HttpClient` with these exact methods:

```typescript
getProfile(): Observable<AuthUser> {
  return this.http.get<AuthUser>('/api/users/me', { withCredentials: true });
}

updateProfile(request: UpdateProfileRequest): Observable<AuthUser> {
  return this.http.put<AuthUser>('/api/users/me', request, { withCredentials: true });
}
```

Do not add token handling; the existing interceptor supplies the Bearer header and refresh/retry behavior.

- [ ] **Step 5: Run the service tests and commit**

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/features/profile/profile-api.service.spec.ts'
git add src/app/features/profile/profile.models.ts src/app/features/profile/profile-api.service.ts src/app/features/profile/profile-api.service.spec.ts
git commit -m "feat: add profile API client"
```

### Task 2: Add in-memory session profile replacement

**Files:**
- Modify: `frontend/src/app/core/auth/auth-session.service.ts`
- Modify: `frontend/src/app/core/auth/auth-session.service.spec.ts`

**Interfaces:**
- Consumes `AuthUser` from the existing auth model.
- Produces `AuthSessionService.updateUser(user: AuthUser): void` without changing token or expiration state.

- [ ] **Step 1: Write the failing state test**

Set a session with access token `token-a`, expiration `2099-01-01T00:00:00.000Z`, and user `Ada`. Call `updateUser` with the same ID and a changed name/email. Assert `currentUser` is updated while `accessToken` remains `token-a`, `isAuthenticated` remains true, and no Web Storage API is called.

- [ ] **Step 2: Run the focused test for red evidence**

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/core/auth/auth-session.service.spec.ts'
```

Expected: failure because `updateUser` does not exist.

- [ ] **Step 3: Implement `updateUser`**

Add a synchronous method assigning only `this.user = user`. Do not call `setSession`, do not replace the token, and do not add persistence.

- [ ] **Step 4: Run auth session tests and commit**

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/core/auth/auth-session.service.spec.ts'
git add src/app/core/auth/auth-session.service.ts src/app/core/auth/auth-session.service.spec.ts
git commit -m "feat: update in-memory profile session"
```

### Task 3: Define failing profile component tests

**Files:**
- Create: `frontend/src/app/features/profile/profile.component.spec.ts`
- Create: `frontend/src/app/features/profile/profile.component.ts`
- Create: `frontend/src/app/features/profile/profile.component.html`
- Create: `frontend/src/app/features/profile/profile.component.css`

**Interfaces:**
- Consumes `ProfileApiService`, `AuthSessionService`, `Router`, and Spartan UI imports.
- Produces a standalone `ProfileComponent` with form controls `name`, `email`, `currentPassword`, `newPassword`, and `confirmNewPassword`.

- [ ] **Step 1: Write loading and display tests**

Provide a spy `ProfileApiService` whose `getProfile()` returns `of({ id: 'user-1', name: 'Ada Lovelace', email: 'ada@example.com' })`. Assert the rendered form contains the name and email values and that current/new/confirmation password input values are all empty.

- [ ] **Step 2: Write validation tests**

Set the name to `Al`, email to `invalid`, and click save. Assert `updateProfile` is not called and field errors are visible. Set only `newPassword` and assert the password-group error is visible and no request is sent.

- [ ] **Step 3: Write success and session tests**

Return an updated user from `updateProfile`. Submit a valid form and assert the exact request object, `session.updateUser(updatedUser)`, a success message, and empty password input values after completion.

- [ ] **Step 4: Write API error and duplicate-submit tests**

Return a `400` response containing `{ code: 'validation_error', errors: { email: ['Email is invalid.'] } }` and assert the email error renders without exposing raw response internals. Use a `Subject` for an in-flight update and click save twice; assert one API call and a disabled save button.

- [ ] **Step 5: Run the focused tests for red evidence**

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/features/profile/profile.component.spec.ts'
```

Expected: compilation failure because the component and profile service do not exist.

### Task 4: Implement the Spartan profile component

**Files:**
- Modify: `frontend/src/app/features/profile/profile.component.ts`
- Modify: `frontend/src/app/features/profile/profile.component.html`
- Modify: `frontend/src/app/features/profile/profile.component.css`
- Test: `frontend/src/app/features/profile/profile.component.spec.ts`

**Interfaces:**
- Consumes `ProfileApiService.getProfile/updateProfile`, `AuthSessionService.updateUser`, and the existing Spartan UI import conventions.
- Produces the accessible `/profile` screen behavior described by the specification.

- [ ] **Step 1: Create the standalone reactive form**

Declare the five controls with initial empty values. Apply required and length/email validators to name/email. Add a form-level validator that treats empty password fields as no password change and requires all three when one is non-empty. Apply the six-character minimum to `newPassword`.

- [ ] **Step 2: Implement initial load**

Call `getProfile()` once in the initialization lifecycle. Set only name and email with the response and leave all password controls empty. Track `isLoading` and `loadError`; render a retry button that calls the same load method after a failed request.

- [ ] **Step 3: Implement save behavior**

Mark the form touched and return when invalid or already saving. Set `isSaving`, clear previous messages, call `updateProfile(form.getRawValue())`, call `session.updateUser(response)` on success, patch name/email from the response, reset only the three password controls to empty values, and set a safe success message. Use `finalize` to clear `isSaving`.

- [ ] **Step 4: Implement safe error mapping**

For a `400` validation response, map `errors.name`, `errors.email`, and the password keys to control errors or a form-level error. For all other failures, show `Unable to update your profile. Please try again.` Do not render `error.message`, response bodies, tokens, or server trace IDs as UI text.

- [ ] **Step 5: Build the Spartan template**

Use the existing Spartan card, label, input, button, and status/alert imports. Include accessible labels, `autocomplete="name"`, `autocomplete="email"`, `autocomplete="current-password"`, and `autocomplete="new-password"`. Include a dashboard navigation link and a save button with a saving label. Keep input borders and background styling consistent with the current light theme.

- [ ] **Step 6: Run component tests and commit**

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/features/profile/profile.component.spec.ts'
git add src/app/features/profile
git commit -m "feat: add Spartan profile form"
```

### Task 5: Add protected routing and dashboard navigation

**Files:**
- Modify: `frontend/src/app/app.routes.ts`
- Create: `frontend/src/app/app.routes.spec.ts`
- Modify: `frontend/src/app/features/dashboard/dashboard.component.ts`
- Modify: `frontend/src/app/features/dashboard/dashboard.component.html`
- Modify: `frontend/src/app/features/dashboard/dashboard.component.spec.ts`

**Interfaces:**
- Consumes the standalone `ProfileComponent` and existing `authGuard`.
- Produces lazy protected `/profile` navigation without changing logout behavior.

- [ ] **Step 1: Write route and navigation tests**

Assert the route configuration contains a `profile` route with `canActivate: [authGuard]` and a lazy `loadComponent`. Assert the dashboard renders a link to `/profile`. Keep the existing logout tests unchanged and passing.

- [ ] **Step 2: Add the lazy protected route**

Add:

```typescript
{
  path: 'profile',
  canActivate: [authGuard],
  loadComponent: () => import('./features/profile/profile.component')
    .then(({ ProfileComponent }) => ProfileComponent),
}
```

- [ ] **Step 3: Add dashboard navigation**

Add a normal Angular router link to `/profile` using existing button/link styling. Do not introduce a second logout implementation or make the dashboard fetch profile data again.

- [ ] **Step 4: Run routing/dashboard tests and commit**

```text
npm.cmd test -- --watch=false --browsers=ChromeHeadless --include='src/app/features/dashboard/*.spec.ts' --include='src/app/app.routes.spec.ts'
git add src/app/app.routes.ts src/app/features/dashboard
git commit -m "feat: protect profile navigation"
```

### Task 6: Run complete frontend verification

**Files:**
- Modify: `frontend/src/app/features/profile/README.md`
- Create: `docs/superpowers/sdd/2026-08-31-profile/frontend-progress.md`

**Interfaces:**
- Consumes the completed profile API, session, component, and route behavior.
- Produces frontend verification evidence for the final cross-application review.

- [ ] **Step 1: Run the frontend test suite**

```text
npm.cmd test --prefix frontend -- --watch=false --browsers=ChromeHeadless
```

Expected: all existing auth/dashboard tests and new profile tests pass.

- [ ] **Step 2: Run the production build**

```text
npm.cmd run build --prefix frontend
```

Expected: the Angular production build succeeds with the existing Spartan/Tailwind configuration.

- [ ] **Step 3: Record frontend evidence**

Update `frontend/src/app/features/profile/README.md` with the implemented route and service responsibilities. Write `frontend-progress.md` with commands, test counts, build result, and any environment limitation. Do not record tokens, passwords, or private browser data.

- [ ] **Step 4: Commit frontend verification documentation**

```text
git add frontend/src/app/features/profile/README.md docs/superpowers/sdd/2026-08-31-profile/frontend-progress.md
git commit -m "docs: verify profile frontend"
```

## Frontend Plan Self-Review

- Spec coverage: protected route, API contract, form validation, password safety, session continuity, Spartan UI, safe errors, loading/success states, navigation, tests, and build verification each have explicit tasks.
- Placeholder scan: no unresolved implementation placeholder is required; all API paths, model fields, component controls, commands, and expected outputs are explicit.
- Type consistency: `UpdateProfileRequest`, `ProfileApiService`, `AuthSessionService.updateUser`, and `ProfileComponent` are introduced before later tasks consume them.
- Dependency order: frontend service and session contracts can be tested first, component work follows those contracts, routing follows the component, and complete verification follows the backend endpoint contract and all frontend tasks.

## Review remediation

- Prevent the auth interceptor from refreshing or clearing a valid session for
  the profile's structured `401 invalid_credentials` response.
- Use trim-aware profile validators for names, emails, and non-empty password
  values, and add regression coverage for whitespace-only values.
- Use Angular `routerLink` for profile-to-dashboard navigation so memory-only
  authentication state survives in-app navigation.
