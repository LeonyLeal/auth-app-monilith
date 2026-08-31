# Authentication features

The authentication feature contains the browser registration flow and will
eventually contain login. Login, JWT, and session handling are not part of the
completed registration slice; social login is out of scope.

## Registration

The registration page is available at `/register`; the application root
redirects there. It submits `POST /api/auth/register` with:

```json
{
  "name": "Ada Lovelace",
  "email": "ada@example.com",
  "password": "secret123",
  "confirmPassword": "secret123"
}
```

The API returns `201 Created` with only the minimal user response:

```json
{
  "id": "...",
  "name": "Ada Lovelace",
  "email": "ada@example.com"
}
```

The form and API reject missing or whitespace-only values, names shorter than
three characters after trimming, invalid email addresses, passwords shorter
than six characters, and mismatched confirmation. These validation failures
return `400`. A case-insensitive duplicate email returns `409 Conflict` with
the stable code `email_already_registered`.

Registration does not log the user in or create a browser session. First-party
bare JWT login/session handling is a later feature slice. Passwords and hashes
are never returned by the API or stored in browser state.
