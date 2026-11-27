using Booking.Application.Exceptions;
using Booking.Domain;
using Ticketing.BuildingBlocks.Web;

namespace Booking.Api.Errors;

internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ProblemDetailsExceptionHandler> logger) : ProblemDetailsExceptionHandler(problemDetailsService, logger)
{
    protected override int? MapToStatusCode(Exception exception) => exception switch
    {
        NotFoundException => StatusCodes.Status404NotFound,
        SeatsUnavailableException or ActiveHoldExistsException or ConcurrencyConflictException => StatusCodes.Status409Conflict,
        BookingRuleException => StatusCodes.Status422UnprocessableEntity,
        _ => null
    };
}
