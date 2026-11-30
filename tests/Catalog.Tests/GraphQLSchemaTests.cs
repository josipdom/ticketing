using Catalog.Api.GraphQL;
using HotChocolate.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Catalog.Tests;

public class GraphQLSchemaTests
{
    [Fact]
    public async Task Schema_ExposesPublishedEventsWithVenueAndNothingToWrite()
    {
        var schema = await new ServiceCollection()
            .AddGraphQLServer()
            .AddQueryType<Query>()
            .AddDataLoader<VenueByIdDataLoader>()
            .BuildSchemaAsync();

        var sdl = schema.ToString();

        Assert.Contains("events: [Event!]!", sdl);
        Assert.Contains("event(id: UUID!): Event", sdl);
        Assert.Contains("venue: Venue", sdl);
        Assert.DoesNotContain("type Mutation", sdl);
    }
}
