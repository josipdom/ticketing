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

## Phase 2: Buying tickets
- [ ] Orders in Booking, purchase saga, `Idempotency-Key` on `POST /orders`
- [ ] Payments service with Stripe test mode, webhook signature check, refunds
- [ ] Ticketing service: issue tickets, signed QR codes, PDF in S3-compatible storage (MinIO locally)
- [ ] Notifications worker: emails through Mailpit locally
- [ ] Fiscalization of receipts (verify current Fiskalizacija 2.0 rules first)
- [ ] "My tickets" page

## Phase 3: High demand and venue day
- [ ] Virtual waiting room (Redis sorted set, admission tokens)
- [ ] Check-in PWA: scan QR, first scan wins
- [ ] GraphQL (HotChocolate) read API for catalog search
- [ ] Organizer pages: create venue and event, live sales counter

## Phase 4: Cloud
- [ ] Terraform: VPC, ECS Fargate, RDS, ElastiCache, Amazon MQ, S3, SES, Secrets Manager
- [ ] CD pipeline: push images to ECR, migration bundles, staging, production
- [ ] Destroy the environment from the pipeline to keep costs low

## Phase 5: Production readiness
- [ ] OpenTelemetry traces and metrics, dashboards, alerts
- [ ] Load test of an on-sale (k6), results in the docs
- [ ] Contract tests for integration events
