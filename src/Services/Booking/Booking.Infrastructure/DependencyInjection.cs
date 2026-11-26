using Booking.Application.Abstractions;
using Booking.Infrastructure.Jobs;
using Booking.Infrastructure.Messaging;
using Booking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ticketing.BuildingBlocks;
using Ticketing.BuildingBlocks.Health;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Catalog;

namespace Booking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetRequiredConnectionString("BookingDb");
        services.AddDbContext<BookingDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres", tags: [HealthCheckExtensions.ReadinessTag]);

        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IHoldRepository, HoldRepository>();
        services.AddScoped<ISeatInventory, SeatInventory>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddMessaging<BookingDbContext>(configuration, "booking")
            .Subscribe<EventPublished, EventPublishedHandler>();

        services.AddHostedService<HoldExpiryJob>();

        return services;
    }
}
