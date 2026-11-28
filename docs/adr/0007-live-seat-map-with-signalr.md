# ADR 0007: Live seat map with SignalR and a Redis backplane

Status: Accepted

## Context
Customers looking at the same event should see seats disappear as others hold them, without
refreshing.

## Decision
- Booking hosts a SignalR hub. Clients join a group per event.
- After a hold, release or expiry is committed, Booking sends `SeatsChanged(eventId, seatIds, status)`
  to the group.
- A Redis backplane forwards messages between Booking instances.
- The hub is read-only and anonymous. All changes go through the authenticated REST API.
- The database stays the source of truth. A client loads the full state after it joins and after
  every reconnect.

## Alternatives
- **Polling** every few seconds: simple, but slow to react and expensive with many viewers.
- **Server-Sent Events**: one-way push is all that is needed, but SignalR adds groups, reconnects
  and scale-out for free in ASP.NET Core.

## Consequences
- A message can be lost if a process dies right after commit. Accepted: it only affects the display,
  and the next load is correct.
- Redis is required for more than one instance. With very many viewers, a dedicated
  connection tier (a separate hub service) can take the WebSocket connections off the API instances.
