namespace Booking.Domain;

// A temporary reservation of seats for one user. It ends by release, expiry or (later) purchase.
public sealed class Hold
{
    public const int MaxSeats = 8;

    private readonly List<string> _seatIds = [];

    private Hold() { }

    public Guid Id { get; private set; }
    public string UserId { get; private set; } = null!;
    public Guid EventId { get; private set; }
    public IReadOnlyList<string> SeatIds => _seatIds;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public HoldStatus Status { get; private set; }
    public uint Version { get; private set; }

    public static Hold Create(
        string userId, BookableEvent @event, IReadOnlyCollection<string> seatIds, DateTimeOffset now, TimeSpan duration)
    {
        if (@event.HasStarted(now))
            throw new BookingRuleException("Seats cannot be held for an event that already started.");
        if (seatIds.Count is 0 or > MaxSeats)
            throw new BookingRuleException($"A hold must contain between 1 and {MaxSeats} seats.");
        if (seatIds.Distinct().Count() != seatIds.Count)
            throw new BookingRuleException("A seat can appear only once in a hold.");

        var hold = new Hold
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            EventId = @event.Id,
            CreatedAt = now,
            ExpiresAt = now + duration,
            Status = HoldStatus.Active
        };
        hold._seatIds.AddRange(seatIds.Order());

        return hold;
    }

    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;

    public void Release()
    {
        EnsureActive();
        Status = HoldStatus.Released;
    }

    // The order takes over the seats; from now on the order's payment deadline decides, not this hold.
    public void MarkOrdered(DateTimeOffset now)
    {
        EnsureActive();
        if (IsExpiredAt(now))
            throw new BookingRuleException("The hold has expired. Select your seats again.");

        Status = HoldStatus.Ordered;
    }

    public void Expire(DateTimeOffset now)
    {
        EnsureActive();
        if (!IsExpiredAt(now))
            throw new BookingRuleException("The hold has not expired yet.");

        Status = HoldStatus.Expired;
    }

    private void EnsureActive()
    {
        if (Status != HoldStatus.Active)
            throw new BookingRuleException($"The hold is already {Status.ToString().ToLowerInvariant()}.");
    }
}

public enum HoldStatus
{
    Active,
    Released,
    Expired,
    Ordered
}
