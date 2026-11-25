using Catalog.Api.Errors;
using Catalog.Api.Events;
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
builder.Services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres", tags: [HealthCheckExtensions.ReadinessTag]);
builder.Services.AddMessaging<CatalogDbContext>(builder.Configuration, "catalog");

builder.Services.AddValidatorsFromAssemblyContaining<EventService>();
builder.Services.AddScoped<EventService>();

var app = builder.Build();

app.UseServiceDefaults();
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    await app.ApplyMigrationsAsync<CatalogDbContext>();
    await app.SeedAsync();
}

await app.RunAsync();
