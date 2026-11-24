namespace Ticketing.BuildingBlocks.Messaging;

internal delegate Task MessageHandler(IServiceProvider services, string payload, CancellationToken cancellationToken);

internal sealed class ConsumerOptions(string queueName)
{
    public string QueueName { get; } = queueName;
    public Dictionary<string, MessageHandler> Handlers { get; } = [];
}
