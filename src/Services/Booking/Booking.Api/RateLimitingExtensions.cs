using System.Threading.RateLimiting;
using Ticketing.BuildingBlocks.Auth;

namespace Booking.Api;

public static class RateLimitingExtensions
{
    public const string HoldsPolicy = "holds";

    // Per instance, in memory. It stops one user from hammering the seat map;
    // global limits belong to the gateway or the waiting room.
    public static IServiceCollection AddBookingRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(HoldsPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.Identity?.IsAuthenticated == true ? context.User.GetUserId() : "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        });
}
