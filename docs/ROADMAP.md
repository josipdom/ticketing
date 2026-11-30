# Roadmap

Each phase ends with something that can be shown in a demo.

## Phase 1: Live seat map (done)
- [x] Solution structure, central package management, building blocks
- [x] Catalog: venues, events, prices, publish, seat map, demo data
- [x] Booking: seat inventory from `EventPublished`, holds, release, expiry job
- [x] Outbox, inbox, dead-letter queue on RabbitMQ
- [x] SignalR hub with Redis backplane, Blazor seat map with countdown
- [x] Keycloak realm with test users and roles, JWT validation in each service
- [x] Gateway (YARP) hosting the web app
- [x] Health checks, correlation ID, Serilog, rate limiting
- [x] Docker compose, CI workflow
- [x] Unit tests, integration tests with Testcontainers (including the parallel seat claim test)

## Phase 2a: Buying tickets (done)
- [x] Orders in Booking, orchestrated purchase saga, `Idempotency-Key` on `POST /orders`
- [x] Unpaid orders expire; a late payment is refunded (compensation)
- [x] Payments service with a simulated provider (Stripe test card names), refunds
- [x] Tickets service: issue tickets, HMAC-signed QR codes
- [x] Checkout and "My tickets" pages
- [x] Unit tests for orders, payments and QR signing; integration tests for idempotency,
      duplicate delivery and late payment

## Phase 2b: After the purchase
- [ ] Stripe test mode: Payment Element, webhook signature check
- [ ] Ticket PDF in S3-compatible storage (MinIO locally)
- [ ] Notifications worker: emails through Mailpit locally
- [ ] Fiscalization of receipts (verify current Fiskalizacija 2.0 rules first)

## Phase 3: High demand and venue day
- [ ] Virtual waiting room (Redis sorted set, admission tokens)
- [ ] Check-in PWA: scan QR, first scan wins
- [x] GraphQL (HotChocolate) read API for the catalog, with a DataLoader for venues
- [ ] Organizer pages: create venue and event, live sales counter

## Phase 4: Cloud
- [ ] Terraform: VPC, ECS Fargate, RDS, ElastiCache, Amazon MQ, S3, SES, Secrets Manager
- [ ] CD pipeline: push images to ECR, migration bundles, staging, production
- [ ] Destroy the environment from the pipeline to keep costs low

## Phase 5: Production readiness
- [ ] OpenTelemetry traces and metrics, dashboards, alerts
- [ ] Load test of an on-sale (k6), results in the docs
- [ ] Contract tests for integration events
