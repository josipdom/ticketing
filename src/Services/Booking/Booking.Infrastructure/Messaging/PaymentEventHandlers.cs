using Booking.Application.Orders;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Payments;

namespace Booking.Infrastructure.Messaging;

internal sealed class PaymentSucceededHandler(OrderService orderService) : IIntegrationEventHandler<PaymentSucceeded>
{
    public Task HandleAsync(PaymentSucceeded integrationEvent, CancellationToken cancellationToken) =>
        orderService.HandlePaymentSucceededAsync(integrationEvent.OrderId, integrationEvent.PaymentId, cancellationToken);
}

internal sealed class PaymentFailedHandler(OrderService orderService) : IIntegrationEventHandler<PaymentFailed>
{
    public Task HandleAsync(PaymentFailed integrationEvent, CancellationToken cancellationToken) =>
        orderService.HandlePaymentFailedAsync(integrationEvent.OrderId, integrationEvent.Reason, cancellationToken);
}

internal sealed class PaymentRefundedHandler(OrderService orderService) : IIntegrationEventHandler<PaymentRefunded>
{
    public Task HandleAsync(PaymentRefunded integrationEvent, CancellationToken cancellationToken) =>
        orderService.HandlePaymentRefundedAsync(integrationEvent.OrderId, cancellationToken);
}
