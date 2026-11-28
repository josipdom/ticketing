# ADR 0003: Transactional outbox and inbox

Status: Accepted

## Context
Services react to each other's events (an event is published, a payment succeeded). Saving to the
database and publishing to RabbitMQ are two separate systems. Either step can fail.

## Decision
- **Outbox**: the integration event is written to an `OutboxMessages` table in the same transaction
  as the business change. A background processor publishes pending messages with publisher confirms
  and marks them processed. It uses `FOR UPDATE SKIP LOCKED` so several instances can run it.
- **Inbox**: a consumer records the message ID in `InboxMessages` in the same transaction as its own
  changes. A redelivered message is detected and skipped.
- Failed messages are retried 3 times, then moved to a per-service dead-letter queue.
- Plain `RabbitMQ.Client`, a small amount of code in `Ticketing.BuildingBlocks`.

## Alternatives
- **Publish directly after SaveChanges.** Simple, but a crash in between loses the message, and a
  publish before commit can announce a change that is rolled back.
- **MassTransit or NServiceBus.** They provide outbox, inbox, retries and sagas out of the box.
  A good choice in a real team. Not used here so that every part of the mechanism is visible and
  can be explained; MassTransit also moved to a commercial license for new major versions.

## Consequences
- Delivery is at least once; effects are exactly once thanks to the inbox.
- Messages arrive with a small delay (the processor polls every second).
- Ordering is per outbox only; consumers must not depend on global order.
