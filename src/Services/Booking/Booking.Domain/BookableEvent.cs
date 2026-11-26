namespace Booking.Domain;

// Booking's own copy of the event, built from EventPublished. Booking never asks Catalog at runtime.
public sealed class BookableEvent
{
    private BookableEvent() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public DateTimeOffset StartsAt { get; private set; }

    public static BookableEvent Create(Guid id, string name, DateTimeOffset startsAt) =>
        new() { Id = id, Name = name, StartsAt = startsAt };

    public bool HasStarted(DateTimeOffset now) => now >= StartsAt;
}
