using Booking.Domain;

namespace Booking.Domain.Tests;

public class HoldTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(10);
    private static readonly BookableEvent Concert = BookableEvent.Create(Guid.NewGuid(), "Concert", Now.AddDays(7));

    [Fact]
    public void Create_ValidSeats_CreatesActiveHoldThatExpiresAfterDuration()
    {
        var hold = Hold.Create("alice", Concert, ["A-1-2", "A-1-1"], Now, Duration);

        Assert.Equal(HoldStatus.Active, hold.Status);
        Assert.Equal(Now + Duration, hold.ExpiresAt);
        Assert.Equal(["A-1-1", "A-1-2"], hold.SeatIds);
    }

    [Fact]
    public void Create_NoSeats_Throws() =>
        Assert.Throws<BookingRuleException>(() => Hold.Create("alice", Concert, [], Now, Duration));

    [Fact]
    public void Create_TooManySeats_Throws()
    {
        var seats = Enumerable.Range(1, Hold.MaxSeats + 1).Select(n => $"A-1-{n}").ToList();

        Assert.Throws<BookingRuleException>(() => Hold.Create("alice", Concert, seats, Now, Duration));
    }

    [Fact]
    public void Create_DuplicateSeat_Throws() =>
        Assert.Throws<BookingRuleException>(() => Hold.Create("alice", Concert, ["A-1-1", "A-1-1"], Now, Duration));

    [Fact]
    public void Create_EventAlreadyStarted_Throws()
    {
        var started = BookableEvent.Create(Guid.NewGuid(), "Started", Now.AddMinutes(-1));

        Assert.Throws<BookingRuleException>(() => Hold.Create("alice", started, ["A-1-1"], Now, Duration));
    }

    [Fact]
    public void Release_ActiveHold_MarksReleased()
    {
        var hold = Hold.Create("alice", Concert, ["A-1-1"], Now, Duration);

        hold.Release();

        Assert.Equal(HoldStatus.Released, hold.Status);
    }

    [Fact]
    public void Release_AlreadyReleased_Throws()
    {
        var hold = Hold.Create("alice", Concert, ["A-1-1"], Now, Duration);
        hold.Release();

        Assert.Throws<BookingRuleException>(hold.Release);
    }

    [Fact]
    public void Expire_AfterExpiryTime_MarksExpired()
    {
        var hold = Hold.Create("alice", Concert, ["A-1-1"], Now, Duration);

        hold.Expire(Now + Duration);

        Assert.Equal(HoldStatus.Expired, hold.Status);
    }

    [Fact]
    public void Expire_BeforeExpiryTime_Throws()
    {
        var hold = Hold.Create("alice", Concert, ["A-1-1"], Now, Duration);

        Assert.Throws<BookingRuleException>(() => hold.Expire(Now.AddMinutes(5)));
    }
}
