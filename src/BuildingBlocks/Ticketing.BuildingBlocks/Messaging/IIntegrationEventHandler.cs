using Ticketing.Contracts;

namespace Ticketing.BuildingBlocks.Messaging;

// The consumer opens a transaction before calling the handler and commits it after adding the
// inbox record, so the handler's changes and "message handled" are saved together.
public interface IIntegrationEventHandler<in TEvent> where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
