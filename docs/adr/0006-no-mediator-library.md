# ADR 0006: No mediator library

Status: Accepted

## Context
Many .NET projects use MediatR to send commands and queries to handlers.

## Decision
Use plain application services (`HoldService`, `EventService`) with one method per use case.
Controllers call them directly. Cross-cutting concerns use ASP.NET Core features: validation in the
service with FluentValidation, errors in an exception handler, logging in middleware.

## Alternatives
- **MediatR.** Decouples controllers from handlers and gives a pipeline for behaviours. It also adds
  indirection (harder to navigate in the IDE), and newer versions need a commercial license.
- **A small own dispatcher.** Possible, but solves a problem this code does not have.

## Consequences
- "Go to definition" leads straight to the logic.
- CQRS stays a design idea: commands change state through the domain, queries read with
  `AsNoTracking` and return DTOs. Separate read models (GraphQL) can be added without a mediator.
