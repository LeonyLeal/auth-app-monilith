# Auth App Client

The Angular client for the Auth App hiring challenge. It uses Angular 21 and
[Spartan UI](https://www.spartan.ng/) for shadcn-style, accessible components
whose styling is owned by this repository.

## Development server

From this directory, install dependencies and start the development server:

```bash
npm ci
npm start -- --host localhost --port 4200
```

Open `http://localhost:4200/` in a browser.

## Build

```bash
npm run build
```

## Unit tests

```bash
npm test -- --watch=false --browsers=ChromeHeadless
```

The application is intentionally organized by feature. Shared Spartan
components live under `libs/ui` and are generated into the repository so they
remain editable and reviewable as part of the SDD workflow.

The client uses relative `/api` URLs. Angular's development proxy forwards
them to `http://localhost:8080`, while the Docker Nginx image forwards the same
paths to the backend service. Access tokens remain in runtime memory only;
refresh tokens are HttpOnly cookies and are never exposed to this application.
