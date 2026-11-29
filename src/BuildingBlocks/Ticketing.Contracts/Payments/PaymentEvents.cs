namespace Ticketing.Contracts.Payments;

public sealed record PaymentSucceeded(Guid PaymentId, Guid OrderId, decimal Amount, DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed record PaymentFailed(Guid PaymentId, Guid OrderId, string Reason, DateTimeOffset OccurredAt) : IIntegrationEvent;

public sealed record PaymentRefunded(Guid PaymentId, Guid OrderId, decimal Amount, DateTimeOffset OccurredAt) : IIntegrationEvent;
