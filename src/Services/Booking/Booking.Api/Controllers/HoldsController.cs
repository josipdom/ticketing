using Booking.Application.Holds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ticketing.BuildingBlocks.Auth;

namespace Booking.Api.Controllers;

[ApiController]
[Route("holds")]
[Authorize]
public sealed class HoldsController(HoldService holdService) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.HoldsPolicy)]
    public async Task<ActionResult<HoldResponse>> Create(CreateHoldRequest request, CancellationToken cancellationToken)
    {
        var hold = await holdService.CreateHoldAsync(User.GetUserId(), request, cancellationToken);
        return Created($"holds/{hold.Id}", hold);
    }

    [HttpGet("current")]
    public async Task<ActionResult<HoldResponse>> GetCurrent([FromQuery] Guid eventId, CancellationToken cancellationToken)
    {
        var hold = await holdService.GetActiveHoldAsync(User.GetUserId(), eventId, cancellationToken);
        if (hold is null)
            return NoContent();

        return hold;
    }

    [HttpDelete("{holdId:guid}")]
    public async Task<IActionResult> Release(Guid holdId, CancellationToken cancellationToken)
    {
        await holdService.ReleaseHoldAsync(User.GetUserId(), holdId, cancellationToken);
        return NoContent();
    }
}
