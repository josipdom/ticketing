using Catalog.Api.Domain;
using Catalog.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.GraphQL;

// Read-only API for browsing. Writes stay in the REST controllers, where validation and
// authorization are explicit. Only published events are visible here.
public sealed class Query
{
    // GraphQL can run root fields in parallel and a DbContext is not thread-safe,
    // so every resolver creates its own context from the factory.
    public async Task<IReadOnlyList<EventNode>> GetEventsAsync(
        [Service] IDbContextFactory<CatalogDbContext> dbContextFactory,
        [Service] TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var events = await dbContext.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Published && e.StartsAt > now)
            .OrderBy(e => e.StartsAt)
            .ToListAsync(cancellationToken);

        return events.Select(EventNode.From).ToList();
    }

    public async Task<EventNode?> GetEventAsync(
        Guid id,
        [Service] IDbContextFactory<CatalogDbContext> dbContextFactory,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var @event = await dbContext.Events.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.Status == EventStatus.Published, cancellationToken);

        return @event is null ? null : EventNode.From(@event);
    }
}
