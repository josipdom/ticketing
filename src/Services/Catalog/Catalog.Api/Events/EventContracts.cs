namespace Catalog.Api.Events;

public sealed record CreateVenueRequest(string Name, string City, IReadOnlyList<SectionRequest> Sections);

public sealed record SectionRequest(string Code, string Name, int Rows, int SeatsPerRow);

public sealed record VenueResponse(Guid Id, string Name, string City, IReadOnlyList<SectionRequest> Sections);

public sealed record CreateEventRequest(
    Guid VenueId, string Name, string? Description, DateTimeOffset StartsAt, IReadOnlyList<SectionPriceRequest> Prices);

public sealed record SectionPriceRequest(string SectionCode, decimal Price);

public sealed record EventSummaryResponse(
    Guid Id, string Name, DateTimeOffset StartsAt, string Status, string VenueName, string City, decimal? PriceFrom);

public sealed record SeatMapResponse(
    Guid EventId, string EventName, DateTimeOffset StartsAt, string VenueName, IReadOnlyList<SeatMapSection> Sections);

public sealed record SeatMapSection(string Code, string Name, decimal Price, IReadOnlyList<SeatMapRow> Rows);

public sealed record SeatMapRow(int Number, IReadOnlyList<string> SeatIds);
