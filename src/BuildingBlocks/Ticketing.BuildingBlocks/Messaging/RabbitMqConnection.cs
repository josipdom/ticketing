using RabbitMQ.Client;

namespace Ticketing.BuildingBlocks.Messaging;

// One connection per process, shared by the publisher, the consumer and the health check.
public sealed class RabbitMqConnection(string connectionString, string clientName) : IAsyncDisposable
{
    public const string Exchange = "ticketing.events";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
            return _connection;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var factory = new ConnectionFactory { Uri = new Uri(connectionString), ClientProvidedName = clientName };
            return _connection ??= await factory.CreateConnectionAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
        _lock.Dispose();
    }
}
