using Payments.Api.Domain;
using Ticketing.BuildingBlocks.Web;

namespace Payments.Api;

internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ProblemDetailsExceptionHandler> logger) : ProblemDetailsExceptionHandler(problemDetailsService, logger)
{
    protected override int? MapToStatusCode(Exception exception) => exception switch
    {
        NotFoundException => StatusCodes.Status404NotFound,
        ConcurrencyConflictException => StatusCodes.Status409Conflict,
        PaymentRuleException => StatusCodes.Status422UnprocessableEntity,
        _ => null
    };
}
