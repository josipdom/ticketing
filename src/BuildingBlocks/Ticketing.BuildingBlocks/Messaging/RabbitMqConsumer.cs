using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Serilog.Context;

namespace Ticketing.BuildingBlocks.Messaging;

internal sealed class RabbitMqConsumer<TDbContext>(
    RabbitMqConnection connection,
    ConsumerOptions options,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<RabbitMqConsumer<TDbContext>> logger) : BackgroundService
    where TDbContext : DbContext
{
    private const string DeadLetterExchange = "ticketing.dead-letter";
    private const int MaxAttempts = 3;
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Handlers.Count == 0)
            return;

        while (_channel is null && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                _channel = await StartConsumingAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Could not start consuming, retrying in {Delay}", ReconnectDelay);
                await Task.Delay(ReconnectDelay, timeProvider, stoppingToken);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null)
            await _channel.DisposeAsync();
    }

    private async Task<IChannel> StartConsumingAsync(CancellationToken cancellationToken)
    {
        var rabbit = await connection.GetAsync(cancellationToken);
        var channel = await rabbit.CreateChannelAsync(cancellationToken: cancellationToken);

        await DeclareTopologyAsync(channel, cancellationToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(channel, delivery, cancellationToken);
        await channel.BasicConsumeAsync(options.QueueName, autoAck: false, consumer, cancellationToken);

        logger.LogInformation("Consuming {Queue} for {Types}", options.QueueName, options.Handlers.Keys);
        return channel;
    }

    // Failed messages go to a per-service dead-letter queue, so one bad message never blocks the queue.
    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        var deadLetterQueue = $"{options.QueueName}.dead-letter";

        await channel.ExchangeDeclareAsync(RabbitMqConnection.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(deadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(deadLetterQueue, DeadLetterExchange, options.QueueName, cancellationToken: cancellationToken);

        var arguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = DeadLetterExchange,
            ["x-dead-letter-routing-key"] = options.QueueName
        };
        await channel.QueueDeclareAsync(options.QueueName, durable: true, exclusive: false, autoDelete: false, arguments, cancellationToken: cancellationToken);

        foreach (var type in options.Handlers.Keys)
            await channel.QueueBindAsync(options.QueueName, RabbitMqConnection.Exchange, type, cancellationToken: cancellationToken);
    }

    private async Task OnReceivedAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var properties = delivery.BasicProperties;
        using var activity = new Activity("consume").Start();
        if (properties.CorrelationId is not null)
            activity.SetBaggage(OutboxMessage.CorrelationIdBaggage, properties.CorrelationId);
        using var _ = LogContext.PushProperty("CorrelationId", properties.CorrelationId);

        if (!Guid.TryParse(properties.MessageId, out var messageId)
            || properties.Type is null
            || !options.Handlers.TryGetValue(properties.Type, out var handler))
        {
            logger.LogError("Rejecting message {MessageId} of unknown type {Type}", properties.MessageId, properties.Type);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            return;
        }

        var payload = Encoding.UTF8.GetString(delivery.Body.Span);

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await HandleOnceAsync(messageId, properties.Type, payload, handler, cancellationToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
                return;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Handling {Type} {MessageId} failed, attempt {Attempt}", properties.Type, messageId, attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), timeProvider, cancellationToken);
            }
        }

        logger.LogError("Moving {Type} {MessageId} to the dead-letter queue", properties.Type, messageId);
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
    }

    private async Task HandleOnceAsync(
        Guid messageId, string type, string payload, MessageHandler handler, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (await dbContext.Set<InboxMessage>().AnyAsync(m => m.Id == messageId, cancellationToken))
        {
            logger.LogInformation("Skipping duplicate {Type} {MessageId}", type, messageId);
            return;
        }

        await handler(scope.ServiceProvider, payload, cancellationToken);

        dbContext.Set<InboxMessage>().Add(new InboxMessage { Id = messageId, Type = type, ProcessedAt = timeProvider.GetUtcNow() });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
