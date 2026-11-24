namespace Ticketing.BuildingBlocks.Messaging;

// Marks a message as handled. Stored in the same transaction as the handler's changes,
// so a redelivered message is skipped instead of applied twice.
public sealed class InboxMessage
{
    public Guid Id { get; init; }
    public required string Type { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }
}
