# ADR 0003: Use SQLite with Versioned EF Core Migrations

**Status:** Accepted for initial baseline  
**Date:** 2026-08-30

## Context

The evaluator must be able to start the complete application with Docker Compose and without installing a database locally. SQLite avoids a separate database container, while the schema still needs to be reproducible and evolvable.

## Decision

Use SQLite stored in a named Docker volume. Keep EF Core migrations in source control and apply pending migrations when the API starts. Do not commit the runtime database file.

## Consequences

- A clean environment creates the database automatically.
- Schema changes are reviewable as code.
- The runtime database persists across container restarts.
- Startup migration is intentionally chosen for this small challenge; a separate migration job would be more appropriate for a larger production system.
