using Ticketing.BuildingBlocks.Web;

namespace Tickets.Api;

internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ProblemDetailsExceptionHandler> logger) : ProblemDetailsExceptionHandler(problemDetailsService, logger)
{
    protected override int? MapToStatusCode(Exception exception) => null;
}
