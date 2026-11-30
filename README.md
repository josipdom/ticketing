# Ticketing platform

An event ticketing platform built with .NET 10 microservices. Browse events, pick seats on a live
seat map, hold them for 10 minutes while everyone else sees them disappear in real time, pay and
get tickets with a signed QR code.

The focus is on the hard parts of ticketing: many people competing for the same seat, holds that
expire, a purchase that spans several services, payments that arrive too late, messages that must
not be lost or applied twice, and services that scale horizontally.

- Architecture, diagrams and trade-offs: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- Decisions: [docs/adr](docs/adr)
- What is built and what comes next: [docs/ROADMAP.md](docs/ROADMAP.md)

## Tech stack

.NET 10, ASP.NET Core, EF Core, PostgreSQL, RabbitMQ (outbox and inbox), Redis, SignalR,
Blazor WebAssembly, YARP, Keycloak (OpenID Connect), FluentValidation, Serilog, xUnit,
NSubstitute, Testcontainers, HotChocolate (GraphQL), QRCoder, Docker, GitHub Actions.

## Run it

Requirements: Docker Desktop.

```
docker compose up --build
```

The first start takes a minute (Keycloak and the images). Demo data is created automatically.

| What | URL |
|---|---|
| Web app | http://localhost:5000 |
| Catalog GraphQL (Nitro UI) | http://localhost:5101/graphql |
| Catalog API (Swagger) | http://localhost:5101/swagger |
| Booking API (Swagger) | http://localhost:5102/swagger |
| Payments API (Swagger) | http://localhost:5103/swagger |
| Tickets API (Swagger) | http://localhost:5104/swagger |
| Keycloak admin (admin / admin) | http://localhost:8080 |
| RabbitMQ management (ticketing / ticketing) | http://localhost:15672 |

Ports 5432, 6379, 5672 and 8080 must be free. Stop other local PostgreSQL, Redis or RabbitMQ
containers first.

### Test users

| User | Password | Roles |
|---|---|---|
| alice | alice | customer |
| bob | bob | customer |
| olivia | olivia | customer, organizer |

These exist only in the local Keycloak realm (`docker/keycloak/ticketing-realm.json`).

### Try the live seat map

1. Open http://localhost:5000 in two browser windows (one normal, one private).
2. Log in as `alice` in one and `bob` in the other.
3. Open the same event in both, select seats in one and click **Hold**.
4. The seats turn grey in the other window immediately. Release them, or wait 10 minutes for expiry.

### Buy tickets

1. Hold seats as above and click **Continue to payment**.
2. On the order page click **Pay with test card** (`pm_card_visa`) or **Pay with a card that is
   declined** (`pm_card_chargeDeclined`).
3. A paid order becomes Confirmed in a second or two and the seats turn Sold for everyone.
   A declined order is cancelled and the seats come back.
4. Open **My tickets** to see the tickets with their QR codes.

Payments are simulated (no Stripe account needed); see
[ADR 0011](docs/adr/0011-simulated-payment-provider.md).

### Call the API directly

Get a token (the `ticketing-dev` client allows the password grant for local testing only):

```powershell
$token = (Invoke-RestMethod -Method Post http://localhost:8080/realms/ticketing/protocol/openid-connect/token -Body @{ grant_type = 'password'; client_id = 'ticketing-dev'; username = 'alice'; password = 'alice' }).access_token
```

Paste it into Swagger (Authorize button) or use it in a request:

```powershell
$eventId = (Invoke-RestMethod http://localhost:5000/api/catalog/events)[0].id
Invoke-RestMethod -Method Post http://localhost:5000/api/booking/holds -ContentType 'application/json' -Headers @{ Authorization = "Bearer $token" } -Body (@{ eventId = $eventId; seatIds = @('A-1-1', 'A-1-2') } | ConvertTo-Json)
```

Query the catalog with GraphQL (no token needed, only published events are visible):

```powershell
Invoke-RestMethod -Method Post http://localhost:5000/api/catalog/graphql -ContentType 'application/json' -Body '{"query":"{ events { name startsAt priceFrom venue { name city } } }"}' | ConvertTo-Json -Depth 5
```

## Run from Visual Studio

1. Start the infrastructure only: `docker compose up postgres redis rabbitmq keycloak`
2. Open `Ticketing.sln`, set multiple startup projects: `Catalog.Api`, `Booking.Api`, `Payments.Api`,
   `Tickets.Api`, `Ticketing.Gateway`.
3. Open http://localhost:5000.

## Tests

```
dotnet test
```

- Unit tests for the domain and application layers.
- Integration tests for Booking run against real PostgreSQL, Redis and RabbitMQ containers
  (Docker must be running). One of them sends 20 parallel requests for the same seat and checks
  that exactly one wins. Others repeat an `Idempotency-Key`, deliver the same payment event twice
  and pay after the order expired.

## Project structure

```
src/
  BuildingBlocks/
    Ticketing.Contracts/        integration events shared between services
    Ticketing.BuildingBlocks/   outbox, inbox, RabbitMQ, auth, health, logging, correlation ID
  Services/
    Catalog/Catalog.Api/        venues, events, prices, seat map (single project)
    Booking/                    seat inventory, holds, orders, purchase saga (Domain, Application, Infrastructure, Api)
    Payments/Payments.Api/      payments, simulated provider, refunds (single project)
    Tickets/Tickets.Api/        tickets and signed QR codes (single project)
  Gateway/Ticketing.Gateway/    YARP reverse proxy, hosts the web app
  Web/Ticketing.Web/            Blazor WebAssembly app
tests/
docs/
docker/keycloak/                realm with clients, roles and test users
```

## Production notes

- Migrations run automatically only in Development. In production they run once per deployment as
  a pipeline step (`dotnet ef migrations bundle`), because several instances migrating at startup
  would race each other.
- Rate limiting is per instance. Global limits belong at the edge (gateway, WAF) and in the
  waiting room.
- Secrets in `docker-compose.yml` and the realm file are local test values. Real environments use
  a secret store.
