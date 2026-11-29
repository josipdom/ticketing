using Booking.Application.Abstractions;
using Booking.Application.Exceptions;
using Booking.Application.Orders;
using Booking.Domain;
using Microsoft.Extensions.Options;
using NSubstitute;
using Ticketing.Contracts;
using Ticketing.Contracts.Booking;

namespace Booking.Application.Tests;

public class OrderServiceTests
{
    private const string UserId = "alice";
    private const string Key = "checkout-1";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly BookableEvent Concert = BookableEvent.Create(Guid.NewGuid(), "Concert", Now.AddDays(7));

    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IHoldRepository _holds = Substitute.For<IHoldRepository>();
    private readonly IEventRepository _events = Substitute.For<IEventRepository>();
    private readonly ISeatInventory _seats = Substitute.For<ISeatInventory>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ISeatNotifier _notifier = Substitute.For<ISeatNotifier>();
    private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _events.GetAsync(Concert.Id, Arg.Any<CancellationToken>()).Returns(Concert);
        _unitOfWork.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task>>()(CancellationToken.None));
        _timeProvider.GetUtcNow().Returns(Now);

        _service = new OrderService(
            _orders, _holds, _events, _seats, _outbox, _unitOfWork, _notifier,
            Options.Create(new OrderOptions()), _timeProvider);
    }

    [Fact]
    public async Task PlaceOrder_ActiveHold_CreatesOrderAndWritesOrderPlacedToOutbox()
    {
        var hold = ActiveHold("A-1-1", "A-1-2");

        var result = await _service.PlaceOrderAsync(UserId, new PlaceOrderRequest(hold.Id), Key, CancellationToken.None);

        Assert.True(result.Created);
        Assert.Equal(100m, result.Order.Total);
        _orders.Received(1).Add(Arg.Any<Order>());
        _outbox.Received(1).Add(Arg.Is<OrderPlaced>(e => e.OrderId == result.Order.Id && e.Amount == 100m));
    }

    [Fact]
    public async Task PlaceOrder_SameIdempotencyKey_ReturnsExistingOrderWithoutCreatingAnother()
    {
        var existing = PendingOrder();
        _orders.GetByIdempotencyKeyAsync(UserId, Key, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _service.PlaceOrderAsync(UserId, new PlaceOrderRequest(existing.HoldId), Key, CancellationToken.None);

        Assert.False(result.Created);
        Assert.Equal(existing.Id, result.Order.Id);
        _orders.DidNotReceiveWithAnyArgs().Add(default!);
        _outbox.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task PlaceOrder_HoldOfAnotherUser_ThrowsNotFound()
    {
        var hold = ActiveHold("A-1-1");

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.PlaceOrderAsync("bob", new PlaceOrderRequest(hold.Id), Key, CancellationToken.None));
    }

    [Fact]
    public async Task PaymentSucceeded_PendingOrder_SellsSeatsAndWritesOrderConfirmed()
    {
        var order = PendingOrder();

        await _service.HandlePaymentSucceededAsync(order.Id, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        await _seats.Received(1).MarkSoldAsync(order.HoldId, Arg.Any<CancellationToken>());
        _outbox.Received(1).Add(Arg.Is<OrderConfirmed>(e => e.OrderId == order.Id && e.EventName == "Concert"));
    }

    [Fact]
    public async Task PaymentSucceeded_DeliveredTwice_SellsSeatsOnce()
    {
        var order = PendingOrder();
        var paymentId = Guid.NewGuid();

        await _service.HandlePaymentSucceededAsync(order.Id, paymentId, CancellationToken.None);
        await _service.HandlePaymentSucceededAsync(order.Id, paymentId, CancellationToken.None);

        await _seats.Received(1).MarkSoldAsync(order.HoldId, Arg.Any<CancellationToken>());
        _outbox.Received(1).Add(Arg.Any<IIntegrationEvent>());
    }

    [Fact]
    public async Task PaymentSucceeded_AfterOrderExpired_RequestsRefundAndKeepsSeatsFree()
    {
        var order = PendingOrder();
        order.Expire(order.PaymentDeadline);

        await _service.HandlePaymentSucceededAsync(order.Id, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(OrderStatus.Refunding, order.Status);
        await _seats.DidNotReceiveWithAnyArgs().MarkSoldAsync(default, default);
        _outbox.Received(1).Add(Arg.Is<RefundRequested>(e => e.OrderId == order.Id && e.Amount == order.Total));
    }

    [Fact]
    public async Task PaymentFailed_PendingOrder_ReleasesSeatsAndNotifies()
    {
        var order = PendingOrder();

        await _service.HandlePaymentFailedAsync(order.Id, "Declined", CancellationToken.None);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        await _seats.Received(1).ReleaseAsync(order.HoldId, Arg.Any<CancellationToken>());
        await _notifier.Received(1).SeatsChangedAsync(
            Concert.Id, Arg.Any<IReadOnlyList<string>>(), SeatStatus.Available, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExpireUnpaidOrders_OverdueOrder_CancelsReleasesAndWritesOrderCancelled()
    {
        var order = PendingOrder();
        var later = order.PaymentDeadline.AddSeconds(1);
        _timeProvider.GetUtcNow().Returns(later);
        _orders.LockOverdueAsync(later, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([order]);

        var expired = await _service.ExpireUnpaidOrdersAsync(CancellationToken.None);

        Assert.Equal(1, expired);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        await _seats.Received(1).ReleaseAsync(order.HoldId, Arg.Any<CancellationToken>());
        _outbox.Received(1).Add(Arg.Is<OrderCancelled>(e => e.OrderId == order.Id));
    }

    private Hold ActiveHold(params string[] seatIds)
    {
        var hold = Hold.Create(UserId, Concert, seatIds, Now, TimeSpan.FromMinutes(10));
        _holds.GetAsync(hold.Id, Arg.Any<CancellationToken>()).Returns(hold);
        _seats.GetHeldSeatsAsync(hold.Id, Arg.Any<CancellationToken>())
            .Returns(seatIds.Select(id => EventSeat.Create(Concert.Id, id, "A", 50m)).ToList());
        return hold;
    }

    private Order PendingOrder()
    {
        var hold = Hold.Create(UserId, Concert, ["A-1-1"], Now, TimeSpan.FromMinutes(10));
        var order = Order.Place(hold, [new OrderLine("A-1-1", "A", 50m)], Key, Now, TimeSpan.FromMinutes(10));
        _orders.GetAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }
}
