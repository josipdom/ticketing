using Booking.Application.Holds;
using Booking.Application.Orders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Booking.Infrastructure.Jobs;

// Releases seats of holds and unpaid orders whose time is up.
// Safe on many instances: each run locks its batch with SKIP LOCKED.
internal sealed class ExpiryJob(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ExpiryJob> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Expiry run failed, retrying in {Interval}", Interval);
            }
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var holds = await scope.ServiceProvider.GetRequiredService<HoldService>().ExpireDueHoldsAsync(cancellationToken);
            if (holds > 0)
                logger.LogInformation("Expired {Count} holds", holds);
        }

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var orders = await scope.ServiceProvider.GetRequiredService<OrderService>().ExpireUnpaidOrdersAsync(cancellationToken);
            if (orders > 0)
                logger.LogInformation("Cancelled {Count} unpaid orders", orders);
        }
    }
}
