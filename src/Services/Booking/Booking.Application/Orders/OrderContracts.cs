using Booking.Domain;

namespace Booking.Application.Orders;

public sealed record PlaceOrderRequest(Guid HoldId);

public sealed record OrderResponse(
    Guid Id,
    Guid EventId,
    string Status,
    decimal Total,
    string Currency,
    IReadOnlyList<OrderLineResponse> Lines,
    DateTimeOffset CreatedAt,
    DateTimeOffset PaymentDeadline,
    string? CancellationReason)
{
    public static OrderResponse From(Order order) => new(
        order.Id,
        order.EventId,
        order.Status.ToString(),
        order.Total,
        Order.Currency,
        order.Lines.Select(line => new OrderLineResponse(line.SeatId, line.SectionCode, line.Price)).ToList(),
        order.CreatedAt,
        order.PaymentDeadline,
        order.CancellationReason);
}

public sealed record OrderLineResponse(string SeatId, string SectionCode, decimal Price);

// Created is false when the same Idempotency-Key was used before and the existing order is returned.
public sealed record PlaceOrderResult(OrderResponse Order, bool Created);

public sealed class OrderOptions
{
    public const string SectionName = "Orders";

    public TimeSpan PaymentWindow { get; init; } = TimeSpan.FromMinutes(10);
}
