using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticketing.BuildingBlocks.Auth;
using Tickets.Api.Tickets;

namespace Tickets.Api.Controllers;

[ApiController]
[Route("tickets")]
[Authorize]
public sealed class TicketsController(TicketService tickets) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TicketResponse>> GetMine(CancellationToken cancellationToken) =>
        tickets.GetForUserAsync(User.GetUserId(), cancellationToken);
}
