using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Booking;

namespace Payments.Api.Payments;

internal sealed class OrderPlacedHandler(PaymentService payments) : IIntegrationEventHandler<OrderPlaced>
{
    public Task HandleAsync(OrderPlaced integrationEvent, CancellationToken cancellationToken) =>
        payments.CreateForOrderAsync(
            integrationEvent.OrderId, integrationEvent.UserId, integrationEvent.Amount, integrationEvent.Currency, cancellationToken);
}

internal sealed class OrderCancelledHandler(PaymentService payments) : IIntegrationEventHandler<OrderCancelled>
{
    public Task HandleAsync(OrderCancelled integrationEvent, CancellationToken cancellationToken) =>
        payments.CancelForOrderAsync(integrationEvent.OrderId, cancellationToken);
}

internal sealed class RefundRequestedHandler(PaymentService payments) : IIntegrationEventHandler<RefundRequested>
{
    public Task HandleAsync(RefundRequested integrationEvent, CancellationToken cancellationToken) =>
        payments.RefundForOrderAsync(integrationEvent.OrderId, cancellationToken);
}
