namespace Catalog.Api.Domain;

public sealed class Venue
{
    private readonly List<Section> _sections = [];

    private Venue() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string City { get; private set; } = null!;
    public IReadOnlyList<Section> Sections => _sections;

    public static Venue Create(string name, string city, IEnumerable<Section> sections)
    {
        var venue = new Venue { Id = Guid.CreateVersion7(), Name = name, City = city };
        venue._sections.AddRange(sections);

        if (venue._sections.Count == 0)
            throw new CatalogRuleException("A venue needs at least one section.");
        if (venue._sections.DistinctBy(s => s.Code).Count() != venue._sections.Count)
            throw new CatalogRuleException("Section codes must be unique within a venue.");

        return venue;
    }
}
