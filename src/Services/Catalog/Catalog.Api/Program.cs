using Catalog.Api.Errors;
using Catalog.Api.Events;
using Catalog.Api.GraphQL;
using Catalog.Api.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks;
using Ticketing.BuildingBlocks.Health;
using Ticketing.BuildingBlocks.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var connectionString = builder.Configuration.GetRequiredConnectionString("CatalogDb");
builder.Services.AddDbContextFactory<CatalogDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<CatalogDbContext>>().CreateDbContext());
builder.Services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres", tags: [HealthCheckExtensions.ReadinessTag]);
builder.Services.AddMessaging<CatalogDbContext>(builder.Configuration, "catalog");

builder.Services.AddValidatorsFromAssemblyContaining<EventService>();
builder.Services.AddScoped<EventService>();

builder.Services.AddGraphQLServer()
    .AddQueryType<Query>()
    .AddDataLoader<VenueByIdDataLoader>();

var app = builder.Build();

app.UseServiceDefaults();
app.MapControllers();
app.MapGraphQL();

if (app.Environment.IsDevelopment())
{
    await app.ApplyMigrationsAsync<CatalogDbContext>();
    await app.SeedAsync();
}

await app.RunAsync();
