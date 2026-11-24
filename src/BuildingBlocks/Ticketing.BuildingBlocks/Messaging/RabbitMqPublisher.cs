using System.Text;
using RabbitMQ.Client;

namespace Ticketing.BuildingBlocks.Messaging;

internal sealed class RabbitMqPublisher(RabbitMqConnection connection) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IChannel? _channel;

    public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var channel = await GetChannelAsync(cancellationToken);

        var properties = new BasicProperties
        {
            MessageId = message.Id.ToString(),
            CorrelationId = message.CorrelationId,
            Type = message.Type,
            ContentType = "application/json",
            Persistent = true,
            Timestamp = new AmqpTimestamp(message.OccurredAt.ToUnixTimeSeconds())
        };

        // Publisher confirms are on, so this completes only after the broker stored the message.
        await channel.BasicPublishAsync(
            RabbitMqConnection.Exchange, message.Type, mandatory: false, properties,
            Encoding.UTF8.GetBytes(message.Payload), cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync();
        _lock.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
            return _channel;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_channel is not null)
                return _channel;

            var rabbit = await connection.GetAsync(cancellationToken);
            var channel = await rabbit.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                cancellationToken);
            await channel.ExchangeDeclareAsync(
                RabbitMqConnection.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);

            return _channel = channel;
        }
        finally
        {
            _lock.Release();
        }
    }
}
