using Booking.Application.Abstractions;
using Booking.Domain;
using Microsoft.AspNetCore.SignalR;

namespace Booking.Api.Realtime;

internal sealed class SignalRSeatNotifier(IHubContext<SeatHub> hub, ILogger<SignalRSeatNotifier> logger) : ISeatNotifier
{
    public async Task SeatsChangedAsync(
        Guid eventId, IReadOnlyList<string> seatIds, SeatStatus status, CancellationToken cancellationToken)
    {
        // The change is already committed. A failed push must not turn a successful request into an error.
        try
        {
            await hub.Clients.Group(SeatHub.GroupFor(eventId))
                .SendAsync(SeatHub.SeatsChangedMethod, eventId, seatIds, status.ToString(), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not push seat changes for event {EventId}", eventId);
        }
    }
}
