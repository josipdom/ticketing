using Booking.Application.Abstractions;
using Booking.Application.Exceptions;
using Booking.Application.Holds;
using Booking.Domain;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Booking.Application.Tests;

public class HoldServiceTests
{
    private const string UserId = "alice";
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly BookableEvent Concert = BookableEvent.Create(Guid.NewGuid(), "Concert", Now.AddDays(7));

    private readonly IEventRepository _events = Substitute.For<IEventRepository>();
    private readonly IHoldRepository _holds = Substitute.For<IHoldRepository>();
    private readonly ISeatInventory _seats = Substitute.For<ISeatInventory>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ISeatNotifier _notifier = Substitute.For<ISeatNotifier>();
    private readonly HoldService _service;

    public HoldServiceTests()
    {
        _events.GetAsync(Concert.Id, Arg.Any<CancellationToken>()).Returns(Concert);
        _unitOfWork.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _seats.GetSeatsAsync(Concert.Id, Arg.Any<CancellationToken>())
            .Returns([EventSeat.Create(Concert.Id, "A-1-1", "A", 50m), EventSeat.Create(Concert.Id, "A-1-2", "A", 50m)]);

        var timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(Now);

        _service = new HoldService(
            _events, _holds, _seats, _unitOfWork, _notifier,
            new CreateHoldRequestValidator(), Options.Create(new HoldOptions()), timeProvider);
    }

    [Fact]
    public async Task CreateHold_AllSeatsClaimed_ReturnsHoldAndNotifies()
    {
        ClaimReturns(2);

        var hold = await _service.CreateHoldAsync(UserId, new CreateHoldRequest(Concert.Id, ["A-1-1", "A-1-2"]), CancellationToken.None);

        Assert.Equal(100m, hold.Total);
        Assert.Equal(Now.AddMinutes(10), hold.ExpiresAt);
        _holds.Received(1).Add(Arg.Is<Hold>(h => h.UserId == UserId));
        await _notifier.Received(1).SeatsChangedAsync(Concert.Id, Arg.Any<IReadOnlyList<string>>(), SeatStatus.Held, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateHold_SomeSeatTaken_ThrowsAndDoesNotNotify()
    {
        ClaimReturns(1);

        await Assert.ThrowsAsync<SeatsUnavailableException>(() =>
            _service.CreateHoldAsync(UserId, new CreateHoldRequest(Concert.Id, ["A-1-1", "A-1-2"]), CancellationToken.None));

        await _notifier.DidNotReceiveWithAnyArgs().SeatsChangedAsync(default, default!, default, default);
    }

    [Fact]
    public async Task CreateHold_UnknownEvent_ThrowsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.CreateHoldAsync(UserId, new CreateHoldRequest(Guid.NewGuid(), ["A-1-1"]), CancellationToken.None));

    [Fact]
    public async Task CreateHold_ActiveHoldExists_ThrowsConflict()
    {
        var existing = Hold.Create(UserId, Concert, ["A-1-1"], Now.AddMinutes(-1), TimeSpan.FromMinutes(10));
        _holds.GetActiveAsync(Concert.Id, UserId, Arg.Any<CancellationToken>()).Returns(existing);

        await Assert.ThrowsAsync<ActiveHoldExistsException>(() =>
            _service.CreateHoldAsync(UserId, new CreateHoldRequest(Concert.Id, ["A-1-2"]), CancellationToken.None));
    }

    [Fact]
    public async Task CreateHold_PreviousHoldExpiredButNotProcessed_ExpiresItAndCreatesNewHold()
    {
        var existing = Hold.Create(UserId, Concert, ["A-1-1"], Now.AddMinutes(-20), TimeSpan.FromMinutes(10));
        _holds.GetActiveAsync(Concert.Id, UserId, Arg.Any<CancellationToken>()).Returns(existing);
        ClaimReturns(1);

        await _service.CreateHoldAsync(UserId, new CreateHoldRequest(Concert.Id, ["A-1-2"]), CancellationToken.None);

        Assert.Equal(HoldStatus.Expired, existing.Status);
        await _seats.Received(1).ReleaseAsync(existing.Id, Arg.Any<CancellationToken>());
        await _notifier.Received(1).SeatsChangedAsync(Concert.Id, existing.SeatIds, SeatStatus.Available, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReleaseHold_SomeoneElsesHold_ThrowsNotFound()
    {
        var hold = Hold.Create("bob", Concert, ["A-1-1"], Now, TimeSpan.FromMinutes(10));
        _holds.GetAsync(hold.Id, Arg.Any<CancellationToken>()).Returns(hold);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.ReleaseHoldAsync(UserId, hold.Id, CancellationToken.None));
        Assert.Equal(HoldStatus.Active, hold.Status);
    }

    [Fact]
    public async Task ReleaseHold_OwnHold_ReleasesSeatsAndNotifies()
    {
        var hold = Hold.Create(UserId, Concert, ["A-1-1"], Now, TimeSpan.FromMinutes(10));
        _holds.GetAsync(hold.Id, Arg.Any<CancellationToken>()).Returns(hold);

        await _service.ReleaseHoldAsync(UserId, hold.Id, CancellationToken.None);

        Assert.Equal(HoldStatus.Released, hold.Status);
        await _seats.Received(1).ReleaseAsync(hold.Id, Arg.Any<CancellationToken>());
        await _notifier.Received(1).SeatsChangedAsync(Concert.Id, hold.SeatIds, SeatStatus.Available, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExpireDueHolds_ExpiresLockedHoldsAndNotifies()
    {
        var due = Hold.Create("bob", Concert, ["A-1-1"], Now.AddMinutes(-15), TimeSpan.FromMinutes(10));
        _holds.LockExpiredAsync(Now, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([due]);

        var expired = await _service.ExpireDueHoldsAsync(CancellationToken.None);

        Assert.Equal(1, expired);
        Assert.Equal(HoldStatus.Expired, due.Status);
        await _notifier.Received(1).SeatsChangedAsync(Concert.Id, due.SeatIds, SeatStatus.Available, Arg.Any<CancellationToken>());
    }

    private void ClaimReturns(int claimed) =>
        _seats.ClaimAsync(Concert.Id, Arg.Any<IReadOnlyList<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(claimed);
}
