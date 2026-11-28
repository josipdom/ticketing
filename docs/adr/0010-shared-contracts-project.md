# ADR 0010: Shared contracts project

Status: Accepted

## Context
Producers and consumers of integration events need the same message shape.

## Decision
Integration events are records in `Ticketing.Contracts`, referenced by the services in this
monorepo. Rules: only additive changes (new optional fields), never rename or remove; a breaking
change gets a new event type (`EventPublishedV2`) and both are published during migration.
`Ticketing.BuildingBlocks` holds infrastructure only and never domain logic.

## Alternatives
- **Each service defines its own copy** of the messages. Full independence, but drift between copies
  is found only at runtime.
- **A schema registry** (JSON Schema, Avro). Strong guarantees across languages and repositories;
  too much for one .NET monorepo.

## Consequences
- Compile-time safety inside the monorepo.
- If services move to separate repositories, the contracts become a versioned NuGet package.
