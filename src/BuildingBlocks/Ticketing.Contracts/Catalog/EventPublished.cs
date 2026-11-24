namespace Ticketing.Contracts.Catalog;

public sealed record EventPublished(
    Guid EventId,
    string Name,
    DateTimeOffset StartsAt,
    IReadOnlyList<PublishedSeat> Seats,
    DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed record PublishedSeat(string SeatId, string SectionCode, decimal Price);
