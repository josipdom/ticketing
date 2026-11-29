namespace Booking.Domain;

// The purchase saga state. Booking orchestrates: it reacts to payment events and decides
// whether seats are sold, released or the money must go back.
public sealed class Order
{
    public const string Currency = "EUR";

    private readonly List<OrderLine> _lines = [];

    private Order() { }

    public Guid Id { get; private set; }
    public string UserId { get; private set; } = null!;
    public Guid EventId { get; private set; }
    public Guid HoldId { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public IReadOnlyList<OrderLine> Lines => _lines;
    public decimal Total { get; private set; }
    public OrderStatus Status { get; private set; }
    public Guid? PaymentId { get; private set; }
    public string? CancellationReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset PaymentDeadline { get; private set; }
    public uint Version { get; private set; }

    // lines are the seats that are still held by this hold, with the prices stored at publish time.
    public static Order Place(
        Hold hold, IReadOnlyList<OrderLine> lines, string idempotencyKey, DateTimeOffset now, TimeSpan paymentWindow)
    {
        hold.MarkOrdered(now);

        if (!lines.Select(line => line.SeatId).Order().SequenceEqual(hold.SeatIds))
            throw new BookingRuleException("Some seats of the hold are no longer held.");

        var order = new Order
        {
            Id = Guid.CreateVersion7(now),
            UserId = hold.UserId,
            EventId = hold.EventId,
            HoldId = hold.Id,
            IdempotencyKey = idempotencyKey,
            Total = lines.Sum(line => line.Price),
            Status = OrderStatus.PendingPayment,
            CreatedAt = now,
            PaymentDeadline = now + paymentWindow
        };
        order._lines.AddRange(lines.OrderBy(line => line.SeatId));

        return order;
    }

    // Payment events can arrive late or twice. The outcome tells the orchestrator what to do next.
    public PaymentOutcome ApplyPaymentSucceeded(Guid paymentId)
    {
        switch (Status)
        {
            case OrderStatus.PendingPayment:
                Status = OrderStatus.Confirmed;
                PaymentId = paymentId;
                return PaymentOutcome.Confirmed;

            case OrderStatus.Cancelled:
                Status = OrderStatus.Refunding;
                PaymentId = paymentId;
                return PaymentOutcome.RefundRequired;

            default:
                return PaymentOutcome.AlreadyHandled;
        }
    }

    public bool ApplyPaymentFailed(string reason)
    {
        if (Status != OrderStatus.PendingPayment)
            return false;

        Cancel(reason);
        return true;
    }

    public void ApplyRefunded()
    {
        if (Status == OrderStatus.Refunding)
            Status = OrderStatus.Refunded;
    }

    public bool IsPaymentOverdue(DateTimeOffset now) => Status == OrderStatus.PendingPayment && now >= PaymentDeadline;

    public void Expire(DateTimeOffset now)
    {
        if (!IsPaymentOverdue(now))
            throw new BookingRuleException("Only an unpaid order past its deadline can expire.");

        Cancel("Payment was not received in time.");
    }

    private void Cancel(string reason)
    {
        Status = OrderStatus.Cancelled;
        CancellationReason = reason;
    }
}

public sealed record OrderLine(string SeatId, string SectionCode, decimal Price);

public enum OrderStatus
{
    PendingPayment,
    Confirmed,
    Cancelled,
    Refunding,
    Refunded
}

public enum PaymentOutcome
{
    Confirmed,
    RefundRequired,
    AlreadyHandled
}
