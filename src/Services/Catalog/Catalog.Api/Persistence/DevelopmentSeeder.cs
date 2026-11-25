using Catalog.Api.Events;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Persistence;

// Demo data for local runs. It goes through EventService, so publishing also
// sends EventPublished to Booking exactly like a real organizer would.
public static class DevelopmentSeeder
{
    public static async Task SeedAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        if (await dbContext.Venues.AnyAsync())
            return;

        var events = scope.ServiceProvider.GetRequiredService<EventService>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

        var venue = await events.CreateVenueAsync(new CreateVenueRequest("City Arena", "Zagreb",
        [
            new SectionRequest("A", "Floor", 8, 16),
            new SectionRequest("B", "Lower tier", 6, 20),
            new SectionRequest("C", "Balcony", 4, 24)
        ]), CancellationToken.None);

        await CreateAsync(events, venue.Id, "Jazz Night", now.AddDays(14), publish: true, 59m, 39m, 25m);
        await CreateAsync(events, venue.Id, "Symphony Under the Stars", now.AddDays(30), publish: true, 79m, 55m, 35m);
        await CreateAsync(events, venue.Id, "Indie Rock Festival", now.AddDays(60), publish: false, 49m, 35m, 20m);
    }

    private static async Task CreateAsync(
        EventService events, Guid venueId, string name, DateTimeOffset startsAt, bool publish, params decimal[] prices)
    {
        var created = await events.CreateEventAsync(new CreateEventRequest(
            venueId, name, $"{name} at City Arena.", startsAt,
            [new("A", prices[0]), new("B", prices[1]), new("C", prices[2])]), CancellationToken.None);

        if (publish)
            await events.PublishEventAsync(created.Id, CancellationToken.None);
    }
}
