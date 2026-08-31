The protected `/profile` route loads and updates the authenticated user's minimal profile.

- `ProfileApiService` calls `GET /api/users/me` to load the profile and `PUT /api/users/me` with the exact profile update request fields.
- Successful updates replace only the user in the in-memory auth session. Password fields are never populated from responses and are cleared after a successful save.
- The standalone form uses the repository's Spartan UI and Tailwind styling, with client-side validation, loading/success states, and safe server-error messages.
