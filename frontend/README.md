# Auth App Client

The Angular client for the Auth App hiring challenge. It uses Angular 21 and
[Spartan UI](https://www.spartan.ng/) for shadcn-style, accessible components
whose styling is owned by this repository.

## Development server

From this directory, install dependencies and start the development server:

```bash
npm install
npm start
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
