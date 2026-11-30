# Architecture

## Contents
1. [What the system does](#1-what-the-system-does)
2. [Status: built vs designed](#2-status-built-vs-designed)
3. [System overview](#3-system-overview)
4. [Services and their responsibilities](#4-services-and-their-responsibilities)
5. [How services communicate](#5-how-services-communicate)
6. [Main flows](#6-main-flows)
7. [Domain model](#7-domain-model)
8. [Data](#8-data)
9. [Concurrency and consistency](#9-concurrency-and-consistency)
10. [Security](#10-security)
11. [Scaling](#11-scaling)
12. [Observability](#12-observability)
13. [Deployment](#13-deployment)
14. [Delivery: CI/CD and branching](#14-delivery-cicd-and-branching)
15. [Trade-offs at a glance](#15-trade-offs-at-a-glance)

---

## 1. What the system does

A ticketing platform for concerts, theatre and sport events.

- An **organizer** creates a venue with a seat layout, creates an event, sets prices and publishes it.
- A **customer** opens the event, sees a live seat map, picks seats and **holds** them for 10 minutes.
- The customer pays. Tickets with a QR code are issued and emailed, and the receipt is fiscalized.
- At the venue a **scanner** app checks the QR code. Each ticket can be used once.

The hard problems are business problems, not technical ones:

| Problem | Why it is hard |
|---|---|
| Two people click the same seat at the same moment | Exactly one must win, on any number of servers |
| A user holds seats and walks away | Seats must come back automatically |
| Payment arrives after the hold expired | The money must go back, the seat must not be sold twice |
| 50,000 people arrive when sales open | The system must stay up and be fair |
| The same message is delivered twice | Nothing may happen twice (no double ticket, no double refund) |

## 2. Status: built vs designed

| Area | Status |
|---|---|
| Catalog service: venues, events, prices, seat map | Built |
| Booking service: seat inventory, holds, expiry job | Built |
| Live seat map (SignalR + Redis backplane) | Built |
| Gateway (YARP) hosting the Blazor WebAssembly app | Built |
| Keycloak login, JWT validation in each service, roles | Built |
| Outbox, inbox, dead-letter queue (RabbitMQ) | Built |
| Health checks, correlation ID, structured logging, rate limiting | Built |
| Docker compose, CI (build, test, images) | Built |
| Unit and integration tests (Testcontainers) | Built |
| Orders, purchase saga, `Idempotency-Key`, refund on late payment | Built |
| Payments service with a simulated provider (Stripe test card names) | Built |
| Tickets service: issue tickets, signed QR codes, "My tickets" page | Built |
| Real Stripe (Payment Element, webhooks) | Designed (phase 2b) |
| Ticket PDF, check-in | Designed (phase 2b-3) |
| Notifications (email) | Designed (phase 2b) |
| Fiscalization | Designed (phase 2b) |
| Virtual waiting room | Designed (phase 3) |
| GraphQL read API for the catalog (HotChocolate) | Built |
| AWS deployment with Terraform | Designed (phase 4) |
| OpenTelemetry tracing, dashboards, load tests | Designed (phase 5) |

See [ROADMAP.md](ROADMAP.md) for the phases.

## 3. System overview

```mermaid
flowchart LR
    subgraph Clients
        Web[Blazor WebAssembly app]
        Scanner[Scanner PWA - planned]
    end

    Web -->|HTTPS, WebSocket| Gateway[Gateway - YARP]
    Scanner -.-> Gateway
    Web -->|OpenID Connect login| Keycloak[(Keycloak)]

    Gateway --> Catalog[Catalog service]
    Gateway --> Booking[Booking service]
    Gateway --> Payments[Payments service]
    Gateway --> Tickets[Tickets service]

    Catalog --> CatalogDb[(PostgreSQL: catalog)]
    Booking --> BookingDb[(PostgreSQL: booking)]
    Booking --> Redis[(Redis)]
    Payments --> PaymentsDb[(PostgreSQL: payments)]
    Tickets --> TicketsDb[(PostgreSQL: tickets)]

    Catalog <--> Rabbit{{RabbitMQ}}
    Booking <--> Rabbit
    Payments <--> Rabbit
    Tickets <--> Rabbit
    Notifications[Notifications worker] -.-> Rabbit

    Payments -.-> Stripe[Stripe - simulated today]
    Tickets -.-> Fiscal[Tax Administration - fiscalization]
    Notifications -.-> Email[Email provider]
```

Solid lines are built. Dashed lines are designed.

Main technology choices:

| Concern | Choice | Why |
|---|---|---|
| Services | ASP.NET Core 10, controllers | Mature, fast, familiar to most .NET teams |
| Data | PostgreSQL, EF Core | Strong transactions, row locks, `SKIP LOCKED`, JSON columns |
| Messaging | RabbitMQ | Simple routing with topic exchanges, dead-letter queues, easy to run locally |
| Real time | SignalR with Redis backplane | Built into ASP.NET Core, works across many instances |
| Identity | Keycloak (OpenID Connect) | Real login, roles, token signing keys, no custom password code |
| Gateway | YARP | A .NET library, configured in JSON, supports WebSockets |
| Frontend | Blazor WebAssembly | Same language and tooling as the backend |
| Catalog read API | GraphQL (HotChocolate) | Clients pick the fields they need; one request for events with venues |

## 4. Services and their responsibilities

Each service owns one part of the business (a bounded context) and its own data.

| Service | Owns | Does not own |
|---|---|---|
| **Catalog** | Venues, seat layouts, events, prices, publishing | Whether a seat is free |
| **Booking** | Seat availability, holds, orders, the purchase saga | Card payments, tickets |
| **Payments** | Payments, the payment provider integration, refunds | What was bought |
| **Tickets** | Tickets, QR codes, check-in, fiscalization of receipts | Prices, seats |
| **Notifications** | Sending emails | Any business decision |
| **Gateway** | Routing, hosting the web app | Any business logic |

Why these boundaries:

- **Catalog vs Booking.** The catalog changes rarely and is read a lot. Seat availability changes
  every second under heavy contention. They scale differently and have different consistency needs.
- **Payments is separate** so that payment data and the provider integration live in one small,
  well-protected place.
- **Tickets is separate** because a ticket lives long after the purchase (check-in, transfer, refund).

Team ownership (for two teams):

| Team | Services |
|---|---|
| Team "Discovery" | Catalog, Gateway, Web app |
| Team "Checkout" | Booking, Payments, Tickets, Notifications |

The contract between teams is the integration events in `Ticketing.Contracts` and the public HTTP APIs.

## 5. How services communicate

Two styles, each for a clear reason:

- **Synchronous HTTP** only from the client through the gateway to one service:
  REST for commands and the hot booking path, GraphQL for browsing the catalog.
  A request never waits on a chain of services.
- **Asynchronous events** between services through RabbitMQ.
  A service publishes a fact ("event published", "payment succeeded"); others react.

Services do not call each other over HTTP. If Catalog is down, Booking still sells seats,
because it has its own copy of what it needs.

### Outbox and inbox

```mermaid
sequenceDiagram
    participant API as Catalog API
    participant DB as Catalog DB
    participant OP as Outbox processor
    participant MQ as RabbitMQ
    participant C as Booking consumer
    participant BDB as Booking DB

    API->>DB: BEGIN, update event, insert OutboxMessage, COMMIT
    loop every second
        OP->>DB: SELECT pending FOR UPDATE SKIP LOCKED
        OP->>MQ: publish (persistent, publisher confirms)
        OP->>DB: mark processed, COMMIT
    end
    MQ->>C: deliver EventPublished
    C->>BDB: BEGIN
    C->>BDB: already in InboxMessages? then skip
    C->>BDB: insert seats + insert InboxMessage, COMMIT
    C->>MQ: ack
```

- **Outbox**: the business change and the message are saved in one transaction.
  A message is never lost and never sent for a change that was rolled back.
- **At-least-once delivery**: if the process dies after publishing but before marking the
  message processed, it is published again.
- **Inbox**: the consumer stores the message ID in the same transaction as its own changes,
  so a duplicate is detected and skipped. Handlers are idempotent by construction.
- **Retries and dead letters**: a failing message is retried 3 times with a short delay and then
  moved to `<service>.dead-letter`, so one bad message never blocks the queue.
- **Correlation ID** travels in the message headers, so one purchase can be followed in the logs
  of every service.

## 6. Main flows

### 6.1 Hold seats (built)

```mermaid
sequenceDiagram
    actor U as Customer
    participant W as Web app
    participant G as Gateway
    participant B as Booking
    participant DB as Booking DB
    participant R as Redis backplane
    actor O as Other customers

    W->>G: WebSocket /hubs/seats, JoinEvent(eventId)
    W->>G: GET /api/booking/events/{id}/seats
    U->>W: select seats, click "Hold"
    W->>G: POST /api/booking/holds (JWT)
    G->>B: POST /holds
    B->>DB: BEGIN
    B->>DB: INSERT hold (unique: one active hold per user and event)
    B->>DB: UPDATE seats SET Held WHERE id IN (...) AND status = Available
    alt all seats updated
        B->>DB: COMMIT
        B->>R: SeatsChanged(Held)
        R-->>O: seats turn grey on every open seat map
        B-->>W: 201 Created (hold, expiresAt, total)
    else some seat already taken
        B->>DB: ROLLBACK
        B-->>W: 409 Conflict
    end
```

The client joins the live group **before** it loads availability, so no change between the
two calls is lost. After a reconnect it reloads the full state.

### 6.2 Hold expiry (built)

A background job runs every 5 seconds on every instance:

1. `SELECT ... FROM "Holds" WHERE Active AND ExpiresAt <= now FOR UPDATE SKIP LOCKED LIMIT 100`
2. Mark each hold expired and set its seats back to Available.
3. Commit, then push `SeatsChanged(Available)`.

`SKIP LOCKED` means instances share the work without processing the same hold twice.
If the user tries to hold again before the job ran, the application expires the old hold itself.

### 6.3 Purchase saga (built)

The purchase spans three services. A distributed transaction is not an option, so it is a
**saga**: a sequence of local transactions, each one writing the next event to the outbox,
with a compensating action for each failure. Booking **orchestrates** it and stores the saga
state in the `Order`.

```mermaid
sequenceDiagram
    actor U as Customer
    participant B as Booking (orchestrator)
    participant P as Payments
    participant T as Tickets

    U->>B: POST /orders (holdId, Idempotency-Key)
    B->>B: hold = Ordered, Order = PendingPayment (10 min to pay)
    B-->>P: OrderPlaced
    P->>P: Payment = Pending
    U->>P: POST /payments/{id}/confirm (test card)
    P->>P: charge through the provider (idempotency key = payment ID)
    alt card accepted
        P-->>B: PaymentSucceeded
        alt order still pending
            B->>B: seats Sold, Order = Confirmed
            B-->>T: OrderConfirmed
            T->>T: issue tickets, sign QR codes
            T-->>B: TicketsIssued (for notifications later)
        else order already cancelled (paid too late)
            B->>B: Order = Refunding
            B-->>P: RefundRequested
            P->>P: refund, Payment = Refunded
            P-->>B: PaymentRefunded
            B->>B: Order = Refunded
        end
    else card declined
        P-->>B: PaymentFailed
        B->>B: Order = Cancelled, seats Available
    end
```

The web app polls the order every second while it waits; the events between services are
asynchronous, so the page shows "processing" for a moment after the click.

What happens when the customer does not pay in time:

1. The expiry job (the same one that expires holds) finds orders past `PaymentDeadline` with
   `FOR UPDATE SKIP LOCKED`, cancels them, releases the seats and writes `OrderCancelled`.
2. Payments reacts to `OrderCancelled` by cancelling the pending payment, so a later "Pay" click
   is refused.
3. If the money was already on its way (the charge succeeded a moment before the cancel arrived),
   Booking receives `PaymentSucceeded` for a cancelled order and starts the **compensation**:
   `RefundRequested`. The seats are never sold twice.

Idempotency on every step:

| Duplicate | What stops it |
|---|---|
| User clicks "Continue to payment" twice, or the browser retries | `Idempotency-Key` header, unique index on `(UserId, IdempotencyKey)`; the second call returns the first order with 200 |
| The same event is delivered twice | Inbox table, and every state change checks the current state first |
| A charge is retried | The provider gets an idempotency key (Stripe supports the same header) |
| Tickets issued twice | Unique index on `(OrderId, SeatId)` in the tickets database |

Order states:

```mermaid
stateDiagram-v2
    [*] --> PendingPayment
    PendingPayment --> Confirmed: PaymentSucceeded
    PendingPayment --> Cancelled: PaymentFailed or payment deadline passed
    Cancelled --> Refunding: PaymentSucceeded arrives late
    Refunding --> Refunded: PaymentRefunded
    Confirmed --> [*]
    Cancelled --> [*]
    Refunded --> [*]
```

Why orchestration and not choreography: the whole flow is visible in one place, the state is
queryable ("where is order X?"), and timeouts are handled by one owner.
See [ADR 0009](adr/0009-purchase-saga-orchestration.md).

The payment provider is simulated: it accepts Stripe's test card names (`pm_card_visa` succeeds,
`pm_card_chargeDeclined` is declined) behind an `IPaymentProvider` interface.
See [ADR 0011](adr/0011-simulated-payment-provider.md).

### 6.4 Tickets and check-in

Built:

- The QR code holds `<ticket id>.<HMAC-SHA256 signature>`. A forged or edited code is rejected
  without a database lookup; the signature is compared in constant time.
  See [ADR 0012](adr/0012-signed-qr-codes.md).

Designed:

- Check-in is `UPDATE tickets SET UsedAt = now WHERE Id = @id AND UsedAt IS NULL`.
  The same pattern as seat holds: the first scan wins, a second scan gets "already used".

### 6.5 Fiscalization (designed)

Croatian receipts must be fiscalized with the Tax Administration. The current rules
(Fiskalizacija 2.0, e-invoices from 2026) must be checked against the official documentation
before implementation.

- Fiscalization runs **after** the purchase, from the outbox, never inside the payment request.
  A slow or unavailable tax service must not block ticket sales.
- Each receipt has a unique number; requests are retried with backoff and are idempotent.
- Receipts that still fail go to a dead-letter queue and raise an alert. The law allows
  late submission within a set period; the exact limits are part of the verification above.

## 7. Domain model

### Booking

```mermaid
classDiagram
    class BookableEvent {
        Guid Id
        string Name
        DateTimeOffset StartsAt
        HasStarted(now) bool
    }
    class EventSeat {
        Guid EventId
        string SeatId
        string SectionCode
        decimal Price
        SeatStatus Status
        Guid? HoldId
    }
    class Hold {
        Guid Id
        string UserId
        Guid EventId
        List~string~ SeatIds
        DateTimeOffset ExpiresAt
        HoldStatus Status
        Create(userId, event, seatIds, now, duration)$ Hold
        Release()
        Expire(now)
        MarkOrdered(now)
    }
    class Order {
        Guid Id
        string UserId
        Guid HoldId
        string IdempotencyKey
        List~OrderLine~ Lines
        decimal Total
        OrderStatus Status
        DateTimeOffset PaymentDeadline
        Place(hold, lines, key, now, window)$ Order
        ApplyPaymentSucceeded(paymentId) PaymentOutcome
        ApplyPaymentFailed(reason) bool
        ApplyRefunded()
        Expire(now)
    }
    BookableEvent "1" --> "*" EventSeat
    BookableEvent "1" --> "*" Hold
    Hold "1" ..> "1..8" EventSeat : claims
    Order "1" --> "1" Hold : created from
```

`ApplyPaymentSucceeded` returns what the orchestrator must do next (`Confirmed`, `RefundRequired`
or `AlreadyHandled`), so the decision stays in the domain and the service only acts on it.

Rules inside `Hold`: 1 to 8 seats, no duplicates, the event has not started, only an active hold
can be released or expired. Rules enforced by the database: a seat is claimed by at most one hold,
a user has at most one active hold per event.

Seat and hold states:

```mermaid
stateDiagram-v2
    state "Seat" as seat {
        [*] --> Available
        Available --> Held: hold created
        Held --> Available: released or expired
        Held --> Sold: order confirmed
    }
```

```mermaid
stateDiagram-v2
    state "Hold" as hold {
        [*] --> Active
        Active --> Released: user releases
        Active --> Expired: time is up
        Active --> Ordered: order placed
    }
```

### Catalog

`Venue` has `Sections` (a grid of rows and seats). `Event` belongs to a venue, has a price per
section and is either Draft or Published. Seat IDs are `Section-Row-Number`, for example `A-3-12`.

## 8. Data

- **Database per service.** Catalog, Booking, Payments and Tickets each have their own database.
  Locally they share one PostgreSQL server to save memory; in production they can be separate instances.
  No service reads another service's tables.
- Booking keeps its **own copy** of event data (name, start time, seats, prices), built from
  `EventPublished`. This is deliberate duplication so Booking works when Catalog is down.
- Sections and prices are stored as JSON columns: they are always read with their parent.

```mermaid
erDiagram
    Events ||--o{ Seats : has
    Events ||--o{ Holds : has
    Holds ||--o{ Seats : "claims (HoldId)"
    Holds ||--o| Orders : "becomes"
    Events {
        uuid Id PK
        text Name
        timestamptz StartsAt
    }
    Seats {
        uuid EventId PK
        text SeatId PK
        text SectionCode
        numeric Price
        text Status
        uuid HoldId
    }
    Holds {
        uuid Id PK
        text UserId
        uuid EventId
        text_array SeatIds
        timestamptz ExpiresAt
        text Status
        xid xmin "concurrency token"
    }
    Orders {
        uuid Id PK
        text UserId
        uuid HoldId FK
        text IdempotencyKey "unique with UserId"
        jsonb Lines
        numeric Total
        text Status
        timestamptz PaymentDeadline
        xid xmin "concurrency token"
    }
    OutboxMessages {
        uuid Id PK
        text Type
        jsonb Payload
        timestamptz ProcessedAt
    }
    InboxMessages {
        uuid Id PK
        text Type
        timestamptz ProcessedAt
    }
```

Migrations: EF Core migrations, applied automatically only in Development. In production they run
as a separate pipeline step (migration bundle), because many instances migrating at startup would
race each other.

## 9. Concurrency and consistency

This is the core of the system.

| Situation | Mechanism |
|---|---|
| Many users claim the same seat | One `UPDATE ... WHERE Status = 'Available'`. PostgreSQL locks the row and re-checks the condition; only the first update matches. The second request sees fewer updated rows and rolls back. |
| Two holds for the same user and event | Partial unique index on `(EventId, UserId) WHERE Status = 'Active'` |
| User releases while the job expires | `xmin` row version on the hold, the second writer gets 409 |
| Several instances run the expiry job or outbox | `FOR UPDATE SKIP LOCKED` |
| Payment event and order expiry at the same moment | `xmin` on the order; the loser retries from the queue and sees the new state |
| Same order placed twice | Unique index on `(UserId, IdempotencyKey)`; the loser returns the winner's order |
| Duplicate message | Inbox table, checked in the handler's transaction |
| Live update lost (network, crash) | The database is the source of truth; clients reload on reconnect |

Why not Redis locks for seats? Redis would make the claim fast, but then there are two sources of
truth and a crash between "lock in Redis" and "write to PostgreSQL" leaves them out of sync.
A single conditional UPDATE is atomic, simple and fast enough: a seat claim touches at most 8 rows
by primary key. See [ADR 0002](adr/0002-seat-claims-with-conditional-update.md).

The integration test `ManyUsersHoldTheSameSeatAtOnce_ExactlyOneWins` sends 20 parallel requests for
one seat against a real PostgreSQL and checks that exactly one succeeds.

## 10. Security

- **Login** with Keycloak (OpenID Connect, authorization code flow with PKCE). The app never sees
  passwords.
- **Access tokens** are JWTs signed by Keycloak. Every service validates the signature, issuer,
  audience (`ticketing-api`) and lifetime itself, with keys from Keycloak's JWKS endpoint.
  The gateway is not trusted blindly; this limits damage if something inside the network is compromised.
- **Roles** (`customer`, `organizer`) come from a `roles` claim. Organizer endpoints use a policy.
- **Ownership**: the user ID always comes from the token (`sub`), never from the request body.
  Another user's hold returns 404, not 403, so IDs cannot be probed.
- **Prices never come from the client.** Booking uses its own copy of the published prices.
- **Rate limiting** per user on hold creation (per instance). Global limits and bot protection
  belong at the edge (gateway, WAF) and in the waiting room.
- **Payments**: today the client sends only a payment method name to the simulated provider.
  With Stripe (designed) card data never touches our servers (Payment Element in the browser),
  and webhooks are verified with Stripe's signature and handled idempotently.
- **Tickets**: QR codes are signed with HMAC-SHA256. The key comes from configuration (a local
  value in `appsettings.Development.json`, a secret store in production).
- **Secrets**: local values are in compose and the realm file for convenience only. In AWS they
  come from Secrets Manager; tokens and keys are never in the repository.
- **Transport**: HTTPS at the load balancer in production; services talk inside a private network.
- **Data protection**: services store only the user ID; personal data lives in Keycloak.
  This keeps GDPR requests (export, delete) in one place.

## 11. Scaling

- **Stateless services.** No in-memory state. Any request can hit any instance.
- **Horizontal scaling** of every service behind a load balancer.
- **SignalR across instances** through the Redis backplane.
- **Background work** (outbox, expiry) is safe on N instances with `SKIP LOCKED`.
- **Reads vs writes.** The catalog is read-heavy and can be cached (Redis, CDN for the seat map
  layout, which never changes after publishing). Availability is small and changes often, so it is
  read from the database and pushed live.
- **Database.** Seat claims touch a few rows by primary key. Read replicas can serve the catalog.
  If one event becomes a hotspot, seats can be partitioned by event.

### Virtual waiting room (designed)

For a "hot" on-sale, the gateway sends users to a queue before they reach the seat map:

1. The user gets a position in a Redis sorted set (score = arrival time).
2. A job admits N users per second, based on how fast Booking can serve them.
3. An admitted user gets a short-lived signed token; Booking only accepts holds with it.

This turns a traffic spike into a steady flow and is fair (first come, first served).

## 12. Observability

Built:

- `/health/live` checks only the process (used for restarts).
- `/health/ready` checks PostgreSQL, RabbitMQ and Redis (used to take an instance out of the load balancer).
- Structured logging with Serilog; every log line carries a correlation ID.
- `X-Correlation-ID` header is accepted or generated, returned in the response and passed in message headers.

Designed:

- OpenTelemetry traces and metrics (ASP.NET Core, EF Core, RabbitMQ) to a collector,
  dashboards in Grafana or CloudWatch.
- Business metrics: holds per minute, conversion from hold to order, expired holds, dead letters.
- Alerts: readiness failing, dead-letter queue not empty, outbox lag above a threshold,
  error rate above a threshold, fiscalization failures.

## 13. Deployment

### Local (built)

`docker compose up` starts PostgreSQL, Redis, RabbitMQ, Keycloak, Catalog, Booking, Payments,
Tickets and the gateway.
Demo data (a venue and events) is created on first start.

### AWS (designed)

```mermaid
flowchart TB
    User((Users)) --> CF[CloudFront + WAF]
    CF --> ALB[Application Load Balancer]
    subgraph VPC
        subgraph Private subnets
            ALB --> GW[Gateway - ECS Fargate]
            GW --> CAT[Catalog - ECS Fargate]
            GW --> BK[Booking - ECS Fargate]
            BK --> EC[(ElastiCache Redis)]
            CAT --> RDS[(RDS PostgreSQL)]
            BK --> RDS
            CAT --> MQ{{Amazon MQ for RabbitMQ}}
            BK --> MQ
        end
    end
    KC[Keycloak on ECS or a managed IdP] --- GW
    TK[Tickets] -.-> S3[(S3 - ticket PDFs)]
    NT[Notifications] -.-> SES[SES - email]
    ALL[All services] -.-> CW[CloudWatch logs and metrics]
```

- Infrastructure as code with Terraform.
- Images in ECR, one ECS service per microservice, autoscaling on CPU and request count.
- Secrets in Secrets Manager, injected as environment variables.
- Cost note: Amazon MQ and NAT gateways cost money even when idle, so the demo environment is
  created and destroyed by the pipeline.

## 14. Delivery: CI/CD and branching

- **GitHub Flow**: `main` is always deployable. Work happens in short-lived feature branches
  (`feature/booking-holds`), merged through pull requests after CI passes and a review.
- **CI** (built): restore, build, unit and integration tests (Testcontainers on the runner),
  build Docker images.
- **CD** (designed): on merge to `main`, push images to ECR, run migration bundles, deploy to a
  staging environment, run smoke tests, then promote to production with a rolling deployment.

```mermaid
flowchart LR
    PR[Pull request] --> CI[Build + unit tests + integration tests]
    CI --> Review[Code review]
    Review --> Main[Merge to main]
    Main --> Images[Build and push images]
    Images --> Migrate[Run migration bundle]
    Migrate --> Staging[Deploy to staging + smoke tests]
    Staging --> Prod[Deploy to production, rolling]
```

## 15. Trade-offs at a glance

| Decision | Chosen | Alternative | Why | ADR |
|---|---|---|---|---|
| Architecture | Few services by business area | Modular monolith | Shows independent scaling of the hot path; a monolith would also be valid for a small team | [0001](adr/0001-service-boundaries.md) |
| Seat claims | Conditional UPDATE in PostgreSQL | Redis locks, optimistic concurrency per seat | One source of truth, atomic, simple | [0002](adr/0002-seat-claims-with-conditional-update.md) |
| Messaging | Outbox + inbox on RabbitMQ.Client | Direct publish, MassTransit | No lost or duplicated effects, and every line is explainable | [0003](adr/0003-outbox-and-inbox.md) |
| Identity | Keycloak, validation in every service | Own JWT issuer, trust the gateway | Real OIDC, key rotation, defense in depth | [0004](adr/0004-keycloak-and-token-validation.md) |
| Code structure | Layers only where the domain is rich | Same layers everywhere | Less ceremony in CRUD services | [0005](adr/0005-structure-per-service.md) |
| Mediator | Plain application services | MediatR | Fewer moving parts, explicit calls, no license question | [0006](adr/0006-no-mediator-library.md) |
| Live updates | SignalR + Redis backplane | Polling, Server-Sent Events | Push to thousands of viewers, works on N instances | [0007](adr/0007-live-seat-map-with-signalr.md) |
| Frontend hosting | Blazor WASM served by the gateway | Separate static site + CORS | One origin, no CORS, simple local setup | [0008](adr/0008-blazor-hosted-by-gateway.md) |
| Purchase flow | Orchestrated saga | Choreography | Visible state, one owner of timeouts | [0009](adr/0009-purchase-saga-orchestration.md) |
| Contracts | Shared contracts project | Duplicate DTOs per service | One monorepo, additive changes only | [0010](adr/0010-shared-contracts-project.md) |
| Payment provider | Simulated, behind an interface | Stripe test mode now | Runs with `docker compose up`, no account or webhook tunnel | [0011](adr/0011-simulated-payment-provider.md) |
| QR codes | HMAC-signed ticket ID | Random token only, asymmetric signature | Fakes rejected offline, one key, simple | [0012](adr/0012-signed-qr-codes.md) |
| Catalog reads | GraphQL next to REST, read-only | REST only, GraphQL for everything | Flexible reads for many client types; writes stay simple and explicit | [0013](adr/0013-graphql-for-catalog-reads.md) |
