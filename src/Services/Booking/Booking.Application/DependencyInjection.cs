using Booking.Application.Holds;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Booking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<HoldService>();
        services.AddValidatorsFromAssemblyContaining<HoldService>();
        return services;
    }
}
