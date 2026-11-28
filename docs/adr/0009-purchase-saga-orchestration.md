# ADR 0009: Purchase as an orchestrated saga (designed)

Status: Proposed

## Context
A purchase involves Booking (seats), Payments (money) and Ticketing (tickets). There is no shared
transaction across services. Payment can succeed after the hold has expired.

## Decision
Booking orchestrates the purchase. An `Order` stores the saga state (PendingPayment, Confirmed,
Cancelled, Refunding, Refunded). Steps communicate through integration events with outbox and inbox.
Each failure has a compensation: an expired hold after a successful payment triggers a refund.
`POST /orders` requires an `Idempotency-Key`, so a retried click does not create two orders.

## Alternatives
- **Choreography**: each service reacts to events with no central owner. Fewer dependencies, but the
  flow is spread across services and harder to follow and to time out.
- **A workflow engine** (Temporal, Step Functions): powerful, but a large new dependency for one flow.

## Consequences
- One place answers "what happened to order X".
- Booking depends on events from Payments and Ticketing; their contracts must stay stable.
