using Booking.Application.Abstractions;
using Booking.Application.Exceptions;
using Booking.Domain;
using Microsoft.Extensions.Options;
using Ticketing.Contracts.Booking;

namespace Booking.Application.Orders;

// Orchestrates the purchase saga. Each step is one local transaction that also writes the next
// integration event to the outbox.
public sealed class OrderService(
    IOrderRepository orders,
    IHoldRepository holds,
    IEventRepository events,
    ISeatInventory seats,
    IOutbox outbox,
    IUnitOfWork unitOfWork,
    ISeatNotifier notifier,
    IOptions<OrderOptions> options,
    TimeProvider timeProvider)
{
    public const int MaxIdempotencyKeyLength = 100;
    private const int ExpiryBatchSize = 100;

    public async Task<PlaceOrderResult> PlaceOrderAsync(
        string userId, PlaceOrderRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        var existing = await orders.GetByIdempotencyKeyAsync(userId, idempotencyKey, cancellationToken);
        if (existing is not null)
            return new PlaceOrderResult(OrderResponse.From(existing), Created: false);

        var hold = await holds.GetAsync(request.HoldId, cancellationToken);
        if (hold is null || hold.UserId != userId)
            throw new NotFoundException($"Hold {request.HoldId} was not found.");

        var lines = (await seats.GetHeldSeatsAsync(hold.Id, cancellationToken))
            .Select(seat => new OrderLine(seat.SeatId, seat.SectionCode, seat.Price))
            .ToList();
        var now = timeProvider.GetUtcNow();
        var order = Order.Place(hold, lines, idempotencyKey, now, options.Value.PaymentWindow);

        try
        {
            await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                orders.Add(order);
                outbox.Add(new OrderPlaced(order.Id, userId, order.EventId, order.Total, Order.Currency, now));
                await unitOfWork.SaveChangesAsync(ct);
            }, cancellationToken);
        }
        catch (DuplicateIdempotencyKeyException)
        {
            var winner = await orders.GetByIdempotencyKeyAsync(userId, idempotencyKey, cancellationToken);
            return new PlaceOrderResult(OrderResponse.From(winner!), Created: false);
        }

        return new PlaceOrderResult(OrderResponse.From(order), Created: true);
    }

    public async Task<OrderResponse> GetOrderAsync(string userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(orderId, cancellationToken);
        if (order is null || order.UserId != userId)
            throw new NotFoundException($"Order {orderId} was not found.");

        return OrderResponse.From(order);
    }

    public async Task<IReadOnlyList<OrderResponse>> GetOrdersAsync(string userId, CancellationToken cancellationToken) =>
        (await orders.GetForUserAsync(userId, cancellationToken)).Select(OrderResponse.From).ToList();

    public async Task HandlePaymentSucceededAsync(Guid orderId, Guid paymentId, CancellationToken cancellationToken)
    {
        var order = await GetRequiredAsync(orderId, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            switch (order.ApplyPaymentSucceeded(paymentId))
            {
                case PaymentOutcome.Confirmed:
                    await seats.MarkSoldAsync(order.HoldId, ct);
                    outbox.Add(await ToConfirmedEventAsync(order, ct));
                    break;

                // The order was cancelled before the money arrived, so the seats may be sold to someone else.
                // Compensation: give the money back.
                case PaymentOutcome.RefundRequired:
                    outbox.Add(new RefundRequested(order.Id, order.Total, timeProvider.GetUtcNow()));
                    break;
            }

            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);
    }

    public async Task HandlePaymentFailedAsync(Guid orderId, string reason, CancellationToken cancellationToken)
    {
        var order = await GetRequiredAsync(orderId, cancellationToken);
        var cancelled = false;

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            cancelled = order.ApplyPaymentFailed(reason);
            if (cancelled)
                await seats.ReleaseAsync(order.HoldId, ct);

            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        if (cancelled)
            await NotifyReleasedAsync(order, cancellationToken);
    }

    public async Task HandlePaymentRefundedAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await GetRequiredAsync(orderId, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            order.ApplyRefunded();
            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);
    }

    public async Task<int> ExpireUnpaidOrdersAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        IReadOnlyList<Order> expired = [];

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            expired = await orders.LockOverdueAsync(now, ExpiryBatchSize, ct);
            foreach (var order in expired)
            {
                order.Expire(now);
                await seats.ReleaseAsync(order.HoldId, ct);
                outbox.Add(new OrderCancelled(order.Id, order.CancellationReason!, now));
            }

            await unitOfWork.SaveChangesAsync(ct);
        }, cancellationToken);

        foreach (var order in expired)
            await NotifyReleasedAsync(order, cancellationToken);

        return expired.Count;
    }

    private async Task<Order> GetRequiredAsync(Guid orderId, CancellationToken cancellationToken) =>
        await orders.GetAsync(orderId, cancellationToken)
            ?? throw new NotFoundException($"Order {orderId} was not found.");

    private async Task<OrderConfirmed> ToConfirmedEventAsync(Order order, CancellationToken cancellationToken)
    {
        var @event = await events.GetAsync(order.EventId, cancellationToken)
            ?? throw new NotFoundException($"Event {order.EventId} was not found.");

        return new OrderConfirmed(
            order.Id,
            order.UserId,
            @event.Id,
            @event.Name,
            @event.StartsAt,
            order.Lines.Select(line => new OrderedSeat(line.SeatId, line.SectionCode, line.Price)).ToList(),
            timeProvider.GetUtcNow());
    }

    private Task NotifyReleasedAsync(Order order, CancellationToken cancellationToken) =>
        notifier.SeatsChangedAsync(
            order.EventId, order.Lines.Select(line => line.SeatId).ToList(), SeatStatus.Available, cancellationToken);
}
