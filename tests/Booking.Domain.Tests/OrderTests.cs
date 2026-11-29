using Booking.Domain;

namespace Booking.Domain.Tests;

public class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan PaymentWindow = TimeSpan.FromMinutes(10);
    private static readonly BookableEvent Concert = BookableEvent.Create(Guid.NewGuid(), "Concert", Now.AddDays(7));

    [Fact]
    public void Place_ActiveHold_CreatesPendingOrderWithTotalAndMarksHoldOrdered()
    {
        var (hold, lines) = HoldWithSeats("A-1-1", "A-1-2");

        var order = Order.Place(hold, lines, "key-1", Now, PaymentWindow);

        Assert.Equal(OrderStatus.PendingPayment, order.Status);
        Assert.Equal(80m, order.Total);
        Assert.Equal(Now + PaymentWindow, order.PaymentDeadline);
        Assert.Equal(HoldStatus.Ordered, hold.Status);
    }

    [Fact]
    public void Place_ExpiredHold_Throws()
    {
        var (hold, lines) = HoldWithSeats("A-1-1");

        Assert.Throws<BookingRuleException>(() => Order.Place(hold, lines, "key-1", Now.AddMinutes(11), PaymentWindow));
    }

    [Fact]
    public void Place_SeatNoLongerHeld_Throws()
    {
        var (hold, _) = HoldWithSeats("A-1-1");

        Assert.Throws<BookingRuleException>(() => Order.Place(hold, [], "key-1", Now, PaymentWindow));
    }

    [Fact]
    public void PaymentSucceeded_PendingOrder_Confirms()
    {
        var order = PendingOrder();

        var outcome = order.ApplyPaymentSucceeded(Guid.NewGuid());

        Assert.Equal(PaymentOutcome.Confirmed, outcome);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
    }

    [Fact]
    public void PaymentSucceeded_Twice_SecondIsIgnored()
    {
        var order = PendingOrder();
        var paymentId = Guid.NewGuid();
        order.ApplyPaymentSucceeded(paymentId);

        Assert.Equal(PaymentOutcome.AlreadyHandled, order.ApplyPaymentSucceeded(paymentId));
        Assert.Equal(OrderStatus.Confirmed, order.Status);
    }

    [Fact]
    public void PaymentSucceeded_AfterOrderExpired_RequiresRefund()
    {
        var order = PendingOrder();
        order.Expire(Now + PaymentWindow);

        var outcome = order.ApplyPaymentSucceeded(Guid.NewGuid());

        Assert.Equal(PaymentOutcome.RefundRequired, outcome);
        Assert.Equal(OrderStatus.Refunding, order.Status);
    }

    [Fact]
    public void Refunded_AfterRefunding_MarksRefunded()
    {
        var order = PendingOrder();
        order.Expire(Now + PaymentWindow);
        order.ApplyPaymentSucceeded(Guid.NewGuid());

        order.ApplyRefunded();

        Assert.Equal(OrderStatus.Refunded, order.Status);
    }

    [Fact]
    public void PaymentFailed_PendingOrder_Cancels()
    {
        var order = PendingOrder();

        Assert.True(order.ApplyPaymentFailed("Declined"));
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void Expire_BeforeDeadline_Throws()
    {
        var order = PendingOrder();

        Assert.Throws<BookingRuleException>(() => order.Expire(Now.AddMinutes(5)));
    }

    private static Order PendingOrder()
    {
        var (hold, lines) = HoldWithSeats("A-1-1");
        return Order.Place(hold, lines, "key-1", Now, PaymentWindow);
    }

    private static (Hold Hold, IReadOnlyList<OrderLine> Lines) HoldWithSeats(params string[] seatIds)
    {
        var hold = Hold.Create("alice", Concert, seatIds, Now, TimeSpan.FromMinutes(10));
        var lines = seatIds.Select(id => new OrderLine(id, "A", 40m)).ToList();
        return (hold, lines);
    }
}
