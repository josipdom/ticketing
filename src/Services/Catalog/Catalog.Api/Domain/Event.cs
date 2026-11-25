namespace Catalog.Api.Domain;

public sealed class Event
{
    private readonly List<SectionPrice> _prices = [];

    private Event() { }

    public Guid Id { get; private set; }
    public Guid VenueId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public EventStatus Status { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public IReadOnlyList<SectionPrice> Prices => _prices;

    public static Event Create(
        Venue venue, string name, string? description, DateTimeOffset startsAt,
        IEnumerable<SectionPrice> prices, DateTimeOffset now)
    {
        if (startsAt <= now)
            throw new CatalogRuleException("An event must start in the future.");

        var @event = new Event
        {
            Id = Guid.CreateVersion7(),
            VenueId = venue.Id,
            Name = name,
            Description = description,
            StartsAt = startsAt,
            Status = EventStatus.Draft
        };
        @event._prices.AddRange(prices);

        var sectionCodes = venue.Sections.Select(s => s.Code).ToHashSet();
        if (@event._prices.Any(p => !sectionCodes.Contains(p.SectionCode)))
            throw new CatalogRuleException("Prices can only be set for sections of the venue.");
        if (@event._prices.Any(p => p.Price <= 0))
            throw new CatalogRuleException("Prices must be greater than zero.");

        return @event;
    }

    // Publishing is the moment seats become sellable, so every section must have a price.
    public void Publish(Venue venue, DateTimeOffset now)
    {
        if (Status != EventStatus.Draft)
            throw new CatalogRuleException("Only a draft event can be published.");
        if (StartsAt <= now)
            throw new CatalogRuleException("An event that already started cannot be published.");
        if (venue.Sections.Any(section => PriceFor(section.Code) is null))
            throw new CatalogRuleException("Every section needs a price before publishing.");

        Status = EventStatus.Published;
        PublishedAt = now;
    }

    public decimal? PriceFor(string sectionCode) =>
        _prices.FirstOrDefault(p => p.SectionCode == sectionCode)?.Price;
}

public enum EventStatus
{
    Draft,
    Published
}

public sealed record SectionPrice(string SectionCode, decimal Price);
