namespace Ticketing.Contracts.Booking;

public sealed record OrderPlaced(
    Guid OrderId, string UserId, Guid EventId, decimal Amount, string Currency, DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed record OrderConfirmed(
    Guid OrderId,
    string UserId,
    Guid EventId,
    string EventName,
    DateTimeOffset StartsAt,
    IReadOnlyList<OrderedSeat> Seats,
    DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed record OrderedSeat(string SeatId, string SectionCode, decimal Price);

public sealed record OrderCancelled(Guid OrderId, string Reason, DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed record RefundRequested(Guid OrderId, decimal Amount, DateTimeOffset OccurredAt) : IIntegrationEvent;
