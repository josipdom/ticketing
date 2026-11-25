using Catalog.Api.Domain;

namespace Catalog.Tests;

public class EventTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private static readonly Venue Arena = Venue.Create("City Arena", "Zagreb",
    [
        new Section("A", "Floor", 2, 3),
        new Section("B", "Balcony", 1, 2)
    ]);

    [Fact]
    public void Section_SeatIds_AreSectionRowAndNumber()
    {
        var seatIds = Arena.Sections[0].SeatIds().ToList();

        Assert.Equal(["A-1-1", "A-1-2", "A-1-3", "A-2-1", "A-2-2", "A-2-3"], seatIds);
    }

    [Fact]
    public void Venue_DuplicateSectionCodes_Throws() =>
        Assert.Throws<CatalogRuleException>(() => Venue.Create("Hall", "Split",
            [new Section("A", "Left", 1, 1), new Section("A", "Right", 1, 1)]));

    [Fact]
    public void Create_StartInThePast_Throws() =>
        Assert.Throws<CatalogRuleException>(() => Event.Create(Arena, "Late", null, Now.AddHours(-1), [], Now));

    [Fact]
    public void Create_PriceForUnknownSection_Throws() =>
        Assert.Throws<CatalogRuleException>(() =>
            Event.Create(Arena, "Show", null, Now.AddDays(1), [new SectionPrice("Z", 10m)], Now));

    [Fact]
    public void Publish_AllSectionsPriced_PublishesEvent()
    {
        var show = Event.Create(Arena, "Show", null, Now.AddDays(1), [new SectionPrice("A", 50m), new SectionPrice("B", 20m)], Now);

        show.Publish(Arena, Now);

        Assert.Equal(EventStatus.Published, show.Status);
        Assert.Equal(Now, show.PublishedAt);
    }

    [Fact]
    public void Publish_SectionWithoutPrice_Throws()
    {
        var show = Event.Create(Arena, "Show", null, Now.AddDays(1), [new SectionPrice("A", 50m)], Now);

        Assert.Throws<CatalogRuleException>(() => show.Publish(Arena, Now));
    }

    [Fact]
    public void Publish_Twice_Throws()
    {
        var show = Event.Create(Arena, "Show", null, Now.AddDays(1), [new SectionPrice("A", 50m), new SectionPrice("B", 20m)], Now);
        show.Publish(Arena, Now);

        Assert.Throws<CatalogRuleException>(() => show.Publish(Arena, Now));
    }
}
