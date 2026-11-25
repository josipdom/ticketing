using Catalog.Api.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.BuildingBlocks.Auth;

namespace Catalog.Api.Controllers;

[ApiController]
[Route("events")]
public sealed class EventsController(EventService eventService) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<EventSummaryResponse>> GetUpcoming(CancellationToken cancellationToken) =>
        eventService.GetUpcomingEventsAsync(cancellationToken);

    [HttpGet("{eventId:guid}/seat-map")]
    public Task<SeatMapResponse> GetSeatMap(Guid eventId, CancellationToken cancellationToken) =>
        eventService.GetSeatMapAsync(eventId, cancellationToken);

    [HttpPost]
    [Authorize(AuthenticationExtensions.OrganizerPolicy)]
    public async Task<ActionResult<EventSummaryResponse>> Create(CreateEventRequest request, CancellationToken cancellationToken)
    {
        var created = await eventService.CreateEventAsync(request, cancellationToken);
        return Created($"events/{created.Id}", created);
    }

    [HttpPost("{eventId:guid}/publish")]
    [Authorize(AuthenticationExtensions.OrganizerPolicy)]
    public async Task<IActionResult> Publish(Guid eventId, CancellationToken cancellationToken)
    {
        await eventService.PublishEventAsync(eventId, cancellationToken);
        return NoContent();
    }
}
