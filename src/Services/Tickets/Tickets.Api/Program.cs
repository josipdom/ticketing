using Microsoft.EntityFrameworkCore;
using Ticketing.BuildingBlocks;
using Ticketing.BuildingBlocks.Health;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Booking;
using Tickets.Api;
using Tickets.Api.Persistence;
using Tickets.Api.Tickets;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var connectionString = builder.Configuration.GetRequiredConnectionString("TicketsDb");
builder.Services.AddDbContext<TicketsDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres", tags: [HealthCheckExtensions.ReadinessTag]);
builder.Services.AddMessaging<TicketsDbContext>(builder.Configuration, "tickets")
    .Subscribe<OrderConfirmed, OrderConfirmedHandler>();

var signing = builder.Configuration.GetSection(TicketSigningOptions.SectionName).Get<TicketSigningOptions>()
    ?? throw new InvalidOperationException("Ticket signing settings are not configured.");
builder.Services.AddSingleton(new TicketCodeSigner(signing));
builder.Services.AddScoped<TicketService>();

var app = builder.Build();

app.UseServiceDefaults();
app.MapControllers();

if (app.Environment.IsDevelopment())
    await app.ApplyMigrationsAsync<TicketsDbContext>();

await app.RunAsync();
