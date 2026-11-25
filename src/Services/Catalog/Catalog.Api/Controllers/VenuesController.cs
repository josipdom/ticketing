using Catalog.Api.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.BuildingBlocks.Auth;

namespace Catalog.Api.Controllers;

[ApiController]
[Route("venues")]
[Authorize(AuthenticationExtensions.OrganizerPolicy)]
public sealed class VenuesController(EventService eventService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<VenueResponse>> Create(CreateVenueRequest request, CancellationToken cancellationToken)
    {
        var created = await eventService.CreateVenueAsync(request, cancellationToken);
        return Created($"venues/{created.Id}", created);
    }
}
