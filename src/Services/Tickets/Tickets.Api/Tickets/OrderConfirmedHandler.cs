using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Booking;

namespace Tickets.Api.Tickets;

internal sealed class OrderConfirmedHandler(TicketService tickets) : IIntegrationEventHandler<OrderConfirmed>
{
    public Task HandleAsync(OrderConfirmed integrationEvent, CancellationToken cancellationToken) =>
        tickets.IssueForOrderAsync(integrationEvent, cancellationToken);
}
