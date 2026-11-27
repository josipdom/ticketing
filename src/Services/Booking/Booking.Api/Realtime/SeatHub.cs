using Microsoft.AspNetCore.SignalR;

namespace Booking.Api.Realtime;

// Anyone looking at an event can watch its seat map, so the hub needs no login.
// It only pushes state; all changes go through the authenticated REST API.
public sealed class SeatHub : Hub
{
    public const string Path = "/hubs/seats";
    public const string SeatsChangedMethod = "SeatsChanged";

    public static string GroupFor(Guid eventId) => $"event:{eventId}";

    public Task JoinEvent(Guid eventId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(eventId));

    public Task LeaveEvent(Guid eventId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(eventId));
}
