namespace Booking.Domain;

// Seat state changes with a single conditional UPDATE (see ISeatInventory), not by loading
// and saving this entity. That lets the database decide who wins when many users click the same seat.
public sealed class EventSeat
{
    private EventSeat() { }

    public Guid EventId { get; private set; }
    public string SeatId { get; private set; } = null!;
    public string SectionCode { get; private set; } = null!;
    public decimal Price { get; private set; }
    public SeatStatus Status { get; private set; }
    public Guid? HoldId { get; private set; }

    public static EventSeat Create(Guid eventId, string seatId, string sectionCode, decimal price) => new()
    {
        EventId = eventId,
        SeatId = seatId,
        SectionCode = sectionCode,
        Price = price,
        Status = SeatStatus.Available
    };
}

public enum SeatStatus
{
    Available,
    Held,
    Sold
}
