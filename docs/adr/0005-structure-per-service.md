# ADR 0005: Code structure chosen per service

Status: Accepted

## Context
Clean architecture layers (Domain, Application, Infrastructure, Api) help when there are real
business rules. They add ceremony when a service is mostly create, read and update.

## Decision
- **Booking** has four projects. Its rules (holds, expiry, concurrency) are the heart of the system
  and are tested without a database.
- **Catalog** is one project with folders (Domain, Events, Persistence, Controllers). Its rules are
  few and live in the `Venue` and `Event` classes.

## Alternatives
- Four projects for every service: consistent, but empty layers and pass-through code in Catalog.
- One project for every service: Booking's rules would be harder to test and to keep independent
  of EF Core.

## Consequences
- Structure follows complexity. If Catalog grows real rules (dynamic pricing), it can be split later.
