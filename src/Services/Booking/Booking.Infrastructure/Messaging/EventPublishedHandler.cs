using Booking.Domain;
using Booking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Catalog;

namespace Booking.Infrastructure.Messaging;

// Builds the seat inventory for a newly published event.
internal sealed class EventPublishedHandler(BookingDbContext dbContext) : IIntegrationEventHandler<EventPublished>
{
    public async Task HandleAsync(EventPublished integrationEvent, CancellationToken cancellationToken)
    {
        if (await dbContext.Events.AnyAsync(e => e.Id == integrationEvent.EventId, cancellationToken))
            return;

        dbContext.Events.Add(BookableEvent.Create(integrationEvent.EventId, integrationEvent.Name, integrationEvent.StartsAt));
        dbContext.Seats.AddRange(integrationEvent.Seats.Select(seat =>
            EventSeat.Create(integrationEvent.EventId, seat.SeatId, seat.SectionCode, seat.Price)));
    }
}
