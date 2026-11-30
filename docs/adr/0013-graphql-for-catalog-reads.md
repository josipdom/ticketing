# ADR 0013: GraphQL for catalog reads

Status: Accepted

## Context
The catalog is read by very different clients: the web app, mobile apps and partner sites that
resell tickets. Each needs different fields (a list page needs name and date, a partner needs
venue and prices). With REST that means many endpoints or responses that carry too much.

## Decision
Catalog exposes a read-only GraphQL endpoint (`/graphql`, HotChocolate) next to its REST API.
- Queries: `events` (upcoming, published) and `event(id)`.
- `Event.venue` is loaded through a batch DataLoader, so a list of 50 events with venues is two
  SQL queries, not 51.
- Each resolver gets its own `DbContext` from `IDbContextFactory`, because GraphQL may run fields
  in parallel and a `DbContext` is not thread-safe.
- The schema uses separate read records (`EventNode`, `VenueNode`), never domain entities.
- Writes (create, publish) stay in REST controllers with validation and the organizer policy.

## Alternatives
- **REST only**: simpler and enough for the web app, but every new client shape needs a new endpoint.
- **GraphQL for everything, including booking**: one style everywhere, but the booking hot path
  needs predictable, cacheable, rate-limited endpoints and clear HTTP status codes.

## Consequences
- One more library and one more endpoint to secure and monitor.
- The schema has no cycles (an event has a venue, a venue has no events), so deep or expensive
  queries are not possible today. Adding cycles would need depth or cost limits.
- Booking availability stays REST plus SignalR; it changes too often to be part of a catalog query.
