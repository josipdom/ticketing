using Catalog.Api.Persistence;
using GreenDonut;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.GraphQL;

// Collects all venue IDs requested in one GraphQL request and loads them with a single query.
public sealed class VenueByIdDataLoader(
    IDbContextFactory<CatalogDbContext> dbContextFactory,
    IBatchScheduler batchScheduler,
    DataLoaderOptions options)
    : BatchDataLoader<Guid, VenueNode>(batchScheduler, options)
{
    protected override async Task<IReadOnlyDictionary<Guid, VenueNode>> LoadBatchAsync(
        IReadOnlyList<Guid> keys, CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Venues.AsNoTracking()
            .Where(v => keys.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, VenueNode.From, cancellationToken);
    }
}
