using Catalog.Api.Domain;
using Catalog.Api.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Catalog;

namespace Catalog.Api.Events;

public sealed class EventService(
    CatalogDbContext dbContext,
    IValidator<CreateVenueRequest> venueValidator,
    IValidator<CreateEventRequest> eventValidator,
    TimeProvider timeProvider)
{
    public async Task<VenueResponse> CreateVenueAsync(CreateVenueRequest request, CancellationToken cancellationToken)
    {
        await venueValidator.ValidateAndThrowAsync(request, cancellationToken);

        var venue = Venue.Create(
            request.Name, request.City,
            request.Sections.Select(s => new Section(s.Code, s.Name, s.Rows, s.SeatsPerRow)));

        dbContext.Venues.Add(venue);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToResponse(venue);
    }

    public async Task<EventSummaryResponse> CreateEventAsync(CreateEventRequest request, CancellationToken cancellationToken)
    {
        await eventValidator.ValidateAndThrowAsync(request, cancellationToken);
        var venue = await GetVenueAsync(request.VenueId, cancellationToken);

        var @event = Event.Create(
            venue, request.Name, request.Description, request.StartsAt,
            request.Prices.Select(p => new SectionPrice(p.SectionCode, p.Price)),
            timeProvider.GetUtcNow());

        dbContext.Events.Add(@event);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToSummary(@event, venue);
    }

    // The status change and the integration event are saved in one transaction (outbox),
    // so Booking can never miss a published event or receive one that was rolled back.
    public async Task PublishEventAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var @event = await dbContext.Events.FirstOrDefaultAsync(e => e.Id == eventId, cancellationToken)
            ?? throw new NotFoundException($"Event {eventId} was not found.");
        var venue = await GetVenueAsync(@event.VenueId, cancellationToken);

        var now = timeProvider.GetUtcNow();
        @event.Publish(venue, now);

        var seats = venue.Sections
            .SelectMany(section => section.SeatIds().Select(seatId =>
                new PublishedSeat(seatId, section.Code, @event.PriceFor(section.Code)!.Value)))
            .ToList();
        dbContext.OutboxMessages.Add(OutboxMessage.From(new EventPublished(@event.Id, @event.Name, @event.StartsAt, seats, now)));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EventSummaryResponse>> GetUpcomingEventsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var rows = await dbContext.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Published && e.StartsAt > now)
            .OrderBy(e => e.StartsAt)
            .Join(dbContext.Venues.AsNoTracking(), e => e.VenueId, v => v.Id, (e, v) => new { Event = e, Venue = v })
            .ToListAsync(cancellationToken);

        return rows.Select(row => ToSummary(row.Event, row.Venue)).ToList();
    }

    public async Task<SeatMapResponse> GetSeatMapAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var @event = await dbContext.Events.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId && e.Status == EventStatus.Published, cancellationToken)
            ?? throw new NotFoundException($"Event {eventId} was not found.");
        var venue = await GetVenueAsync(@event.VenueId, cancellationToken);

        var sections = venue.Sections
            .Select(section => new SeatMapSection(
                section.Code,
                section.Name,
                @event.PriceFor(section.Code)!.Value,
                Enumerable.Range(1, section.Rows)
                    .Select(row => new SeatMapRow(row, section.SeatIdsInRow(row).ToList()))
                    .ToList()))
            .ToList();

        return new SeatMapResponse(@event.Id, @event.Name, @event.StartsAt, venue.Name, sections);
    }

    private async Task<Venue> GetVenueAsync(Guid venueId, CancellationToken cancellationToken) =>
        await dbContext.Venues.FirstOrDefaultAsync(v => v.Id == venueId, cancellationToken)
            ?? throw new NotFoundException($"Venue {venueId} was not found.");

    private static VenueResponse ToResponse(Venue venue) =>
        new(venue.Id, venue.Name, venue.City,
            venue.Sections.Select(s => new SectionRequest(s.Code, s.Name, s.Rows, s.SeatsPerRow)).ToList());

    private static EventSummaryResponse ToSummary(Event @event, Venue venue) =>
        new(@event.Id, @event.Name, @event.StartsAt, @event.Status.ToString(), venue.Name, venue.City,
            @event.Prices.Count == 0 ? null : @event.Prices.Min(p => p.Price));
}
