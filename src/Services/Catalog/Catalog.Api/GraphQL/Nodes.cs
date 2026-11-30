using Catalog.Api.Domain;

namespace Catalog.Api.GraphQL;

// Separate read models, so the schema never exposes domain methods or internal state by accident.
[GraphQLName("Event")]
public sealed record EventNode(
    Guid Id, string Name, string? Description, DateTimeOffset StartsAt, Guid VenueId, IReadOnlyList<PriceNode> Prices)
{
    public decimal PriceFrom => Prices.Min(p => p.Price);

    // Asking for the venue of 50 events runs one query for all of them, not 50 (the N+1 problem).
    public Task<VenueNode?> GetVenueAsync(VenueByIdDataLoader venues, CancellationToken cancellationToken) =>
        venues.LoadAsync(VenueId, cancellationToken);

    public static EventNode From(Event @event) => new(
        @event.Id,
        @event.Name,
        @event.Description,
        @event.StartsAt,
        @event.VenueId,
        @event.Prices.Select(p => new PriceNode(p.SectionCode, p.Price)).ToList());
}

[GraphQLName("Price")]
public sealed record PriceNode(string SectionCode, decimal Price);

[GraphQLName("Venue")]
public sealed record VenueNode(Guid Id, string Name, string City, IReadOnlyList<SectionNode> Sections)
{
    public static VenueNode From(Venue venue) => new(
        venue.Id,
        venue.Name,
        venue.City,
        venue.Sections.Select(s => new SectionNode(s.Code, s.Name, s.Rows, s.SeatsPerRow)).ToList());
}

[GraphQLName("Section")]
public sealed record SectionNode(string Code, string Name, int Rows, int SeatsPerRow);
