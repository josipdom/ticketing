using Booking.Application.Holds;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Controllers;

[ApiController]
[Route("events/{eventId:guid}/seats")]
public sealed class SeatsController(HoldService holdService) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SeatAvailabilityResponse>> GetAvailability(Guid eventId, CancellationToken cancellationToken) =>
        holdService.GetAvailabilityAsync(eventId, cancellationToken);
}
