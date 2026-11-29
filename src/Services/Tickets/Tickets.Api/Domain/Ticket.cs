namespace Tickets.Api.Domain;

public sealed class Ticket
{
    private Ticket() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string UserId { get; private set; } = null!;
    public Guid EventId { get; private set; }
    public string EventName { get; private set; } = null!;
    public DateTimeOffset StartsAt { get; private set; }
    public string SeatId { get; private set; } = null!;
    public string SectionCode { get; private set; } = null!;
    public decimal Price { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public DateTimeOffset? CheckedInAt { get; private set; }

    public static Ticket Issue(
        Guid orderId, string userId, Guid eventId, string eventName, DateTimeOffset startsAt,
        string seatId, string sectionCode, decimal price, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        OrderId = orderId,
        UserId = userId,
        EventId = eventId,
        EventName = eventName,
        StartsAt = startsAt,
        SeatId = seatId,
        SectionCode = sectionCode,
        Price = price,
        IssuedAt = now
    };
}
