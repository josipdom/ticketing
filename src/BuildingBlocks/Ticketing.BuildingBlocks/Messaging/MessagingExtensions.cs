using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ticketing.BuildingBlocks.Health;
using Ticketing.Contracts;

namespace Ticketing.BuildingBlocks.Messaging;

public static class MessagingExtensions
{
    public static MessagingBuilder AddMessaging<TDbContext>(
        this IServiceCollection services, IConfiguration configuration, string serviceName)
        where TDbContext : DbContext
    {
        var connectionString = configuration.GetRequiredConnectionString("RabbitMq");
        var options = new ConsumerOptions(serviceName);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(new RabbitMqConnection(connectionString, serviceName));
        services.AddSingleton<RabbitMqPublisher>();
        services.AddSingleton(options);
        services.AddHostedService<OutboxProcessor<TDbContext>>();
        services.AddHostedService<RabbitMqConsumer<TDbContext>>();

        services.AddHealthChecks().AddRabbitMQ(
            provider => provider.GetRequiredService<RabbitMqConnection>().GetAsync(CancellationToken.None),
            name: "rabbitmq",
            tags: [HealthCheckExtensions.ReadinessTag]);

        return new MessagingBuilder(services, options);
    }
}

public sealed class MessagingBuilder
{
    private readonly IServiceCollection _services;
    private readonly ConsumerOptions _options;

    internal MessagingBuilder(IServiceCollection services, ConsumerOptions options)
    {
        _services = services;
        _options = options;
    }

    public MessagingBuilder Subscribe<TEvent, THandler>()
        where TEvent : IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        _services.AddScoped<IIntegrationEventHandler<TEvent>, THandler>();
        _options.Handlers[typeof(TEvent).Name] = async (services, payload, cancellationToken) =>
        {
            var integrationEvent = JsonSerializer.Deserialize<TEvent>(payload, OutboxMessage.JsonOptions)
                ?? throw new JsonException($"Empty {typeof(TEvent).Name} payload.");
            await services.GetRequiredService<IIntegrationEventHandler<TEvent>>().HandleAsync(integrationEvent, cancellationToken);
        };

        return this;
    }
}
