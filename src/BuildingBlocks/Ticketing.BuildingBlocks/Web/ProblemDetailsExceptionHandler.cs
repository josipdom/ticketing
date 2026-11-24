using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Ticketing.BuildingBlocks.Web;

// Turns exceptions into RFC 7807 responses. Each service only says which of its exceptions
// map to which status code; anything unmapped is a 500 and is logged.
public abstract class ProblemDetailsExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ProblemDetailsExceptionHandler> logger) : IExceptionHandler
{
    protected abstract int? MapToStatusCode(Exception exception);

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception is ValidationException validation
            ? ToValidationProblem(validation)
            : ToProblem(exception);

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private ProblemDetails ToProblem(Exception exception)
    {
        if (MapToStatusCode(exception) is { } status)
            return new ProblemDetails { Status = status, Detail = exception.Message };

        logger.LogError(exception, "Unhandled exception");
        return new ProblemDetails { Status = StatusCodes.Status500InternalServerError };
    }

    private static ValidationProblemDetails ToValidationProblem(ValidationException exception) =>
        new(exception.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
        {
            Status = StatusCodes.Status400BadRequest
        };
}
