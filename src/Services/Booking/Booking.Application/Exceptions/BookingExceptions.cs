namespace Booking.Application.Exceptions;

public sealed class NotFoundException(string message) : Exception(message);

public sealed class SeatsUnavailableException()
    : Exception("One or more seats are no longer available.");

public sealed class ActiveHoldExistsException()
    : Exception("You already hold seats for this event. Release them first.");

// Two requests with the same Idempotency-Key raced; the loser returns the winner's order.
public sealed class DuplicateIdempotencyKeyException() : Exception("An order with this Idempotency-Key already exists.");

public sealed class ConcurrencyConflictException()
    : Exception("The hold was changed by another request. Reload and try again.");
