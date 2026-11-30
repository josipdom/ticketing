# ADR 0011: Simulated payment provider behind an interface

Status: Accepted

## Context
The purchase flow needs a payment step. Stripe test mode is free, but it needs an account, API keys
and a public URL (or the Stripe CLI) for webhooks. That breaks the goal that `docker compose up`
alone runs the whole system, for anyone who clones the repository.

## Decision
Payments talks to the provider only through `IPaymentProvider` (`ChargeAsync`, `RefundAsync`).
The built implementation, `SimulatedPaymentProvider`, accepts Stripe's test payment method names:
`pm_card_visa` succeeds and `pm_card_chargeDeclined` is declined. Every call carries an idempotency
key, as Stripe requires for safe retries.

Everything around the provider is real: the `Payment` entity and its states, the outbox events,
cancelling a payment when the order expires, and the refund compensation.

## Alternatives
- **Stripe test mode now**: the most realistic, but every reviewer would need keys and a webhook
  tunnel before anything runs.
- **No payment service** (Booking marks orders paid): simpler, but hides the hardest part of the
  saga, a payment that arrives after the order was cancelled.

## Consequences
- The whole flow, including declines and late payments, can be shown and tested locally.
- Switching to Stripe means a new `IPaymentProvider`, the Payment Element in the web app and a
  webhook endpoint that verifies Stripe's signature. The rest of the saga does not change.
- The confirm step is synchronous today (the provider answers immediately). With Stripe the result
  arrives through a webhook, which the saga already handles because it only reacts to events.
