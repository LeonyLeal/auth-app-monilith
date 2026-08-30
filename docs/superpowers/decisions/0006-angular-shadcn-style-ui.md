# ADR 0006: Use Spartan UI for the Angular Visual System

**Status:** Accepted for initial implementation  
**Date:** 2026-08-30

## Context

The challenge frontend is Angular, while the original Shadcn UI project targets React. The application needs a consistent, accessible visual system without introducing a large opaque component framework or losing control of styles.

## Decision

Use Spartan UI with Tailwind CSS v4. Spartan provides Angular-compatible accessible primitives and copies its styled component layer into the project, following a Shadcn-inspired ownership model. Add only the components required by the login, registration, dashboard, and profile screens.

## Alternatives considered

- **Original Shadcn UI:** rejected because it is React-oriented and does not integrate with Angular components.
- **Angular Material:** viable and mature, but its opinionated Material visual language does not match the requested Shadcn-style direction.
- **Custom CSS only:** rejected because it increases repeated styling and accessibility work for forms, alerts, and loading states.

## Consequences

- The UI gets reusable Angular-native primitives and a consistent Tailwind-based design.
- Styled components remain visible and editable in the repository.
- Tailwind and Spartan add frontend setup work and must be pinned through package-lock.json.
- UI framework choice does not affect backend contracts, JWT behavior, or application scope.
