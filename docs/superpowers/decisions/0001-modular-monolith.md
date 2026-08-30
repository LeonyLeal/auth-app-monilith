# ADR 0001: Use a Modular Monolith

**Status:** Accepted for initial baseline  
**Date:** 2026-08-30

## Context

The challenge requires an Angular frontend, a .NET API, authentication, persistence, tests, and Docker reproducibility. It does not require independent deployment or scaling of business capabilities.

## Decision

Use one ASP.NET Core application with explicit API, Application, Domain, and Infrastructure boundaries. Organize use cases by feature inside the application layer.

## Consequences

- The solution remains easy to run with Docker Compose.
- Business rules can be tested without HTTP or EF Core.
- The architecture is more explicit than a minimal controller/service layout.
- It introduces modest structural overhead but avoids distributed-system complexity.
