namespace Ticketing.Contracts.Ticketing;

public sealed record TicketsIssued(Guid OrderId, string UserId, IReadOnlyList<Guid> TicketIds, DateTimeOffset OccurredAt) : IIntegrationEvent;
