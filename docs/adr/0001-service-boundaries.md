# ADR 0001: Service boundaries

Status: Accepted

## Context
The platform has clear business areas: the catalog of events, seat booking, payments, tickets and
notifications. They change at different speeds and see very different load. Seat booking is the hot
path during an on-sale; the catalog is mostly read.

## Decision
Split by business area (bounded context) into a small number of services: Catalog, Booking,
Payments, Ticketing, Notifications, plus a gateway. Each service owns its data. Start with Catalog
and Booking; add the others when their phase begins.

## Alternatives
- **Modular monolith.** One deployable with strict modules. Cheaper to run and easier to change
  early. A valid choice for a small team; the module boundaries would be the same as above.
- **Finer services** (Venues, Prices, Seats...). More network calls and deployments without a
  business reason.

## Consequences
- Booking can scale on its own during an on-sale.
- Data is duplicated on purpose (Booking keeps its copy of events and prices).
- More infrastructure: a broker, several databases, distributed tracing becomes important.
