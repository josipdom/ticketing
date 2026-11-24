namespace Ticketing.Contracts;

// Integration events are the public contract between services.
// Only additive changes are allowed, because consumers deploy independently.
public interface IIntegrationEvent
{
    DateTimeOffset OccurredAt { get; }
}
