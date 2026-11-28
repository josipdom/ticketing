# ADR 0002: Seat claims with a conditional UPDATE

Status: Accepted

## Context
Many users can try to hold the same seat at the same moment, on different service instances.
Exactly one must win. A hold contains up to 8 seats and must be all or nothing.

## Decision
PostgreSQL is the only source of truth for seat state. A hold is created in one transaction:

1. Insert the hold.
2. `UPDATE seats SET Status = 'Held', HoldId = @hold WHERE EventId = @event AND SeatId IN (...) AND Status = 'Available'`.
3. If the number of updated rows is smaller than the number of requested seats, roll back and return 409.

Under READ COMMITTED a concurrent UPDATE waits for the row lock and then re-checks the WHERE
condition, so the loser updates zero rows for that seat.

## Alternatives
- **Redis lock per seat (SETNX with TTL).** Fast, but creates a second source of truth. A crash
  between the Redis lock and the database write leaves them out of sync, and a lock that expires
  during a slow request breaks the guarantee.
- **Load seats, change them in C#, save with optimistic concurrency.** Correct, but under heavy
  contention most requests fail with a concurrency error and retry, which adds load exactly when
  the system is busiest.
- **SELECT ... FOR UPDATE, then UPDATE.** Correct, two round trips instead of one, and holds locks longer.

## Consequences
- The rule "a seat has one holder" is enforced by the database, not by code that could be bypassed.
- Seat state changes are not done through domain methods on `EventSeat`. The rule lives in
  `ISeatInventory.ClaimAsync`; this is a deliberate exception to "all rules in the aggregate".
- Proven by an integration test with 20 parallel requests for one seat.
