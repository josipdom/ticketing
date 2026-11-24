using System.Diagnostics;
using System.Text.Json;
using Ticketing.Contracts;

namespace Ticketing.BuildingBlocks.Messaging;

public sealed class OutboxMessage
{
    public const string CorrelationIdBaggage = "correlation_id";

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Guid Id { get; init; }
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public string? CorrelationId { get; init; }
    public DateTimeOffset? ProcessedAt { get; set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent) => new()
    {
        Id = Guid.CreateVersion7(integrationEvent.OccurredAt),
        Type = integrationEvent.GetType().Name,
        Payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonOptions),
        OccurredAt = integrationEvent.OccurredAt,
        CorrelationId = Activity.Current?.GetBaggageItem(CorrelationIdBaggage)
    };
}
