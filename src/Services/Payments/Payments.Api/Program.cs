using Microsoft.EntityFrameworkCore;
using Payments.Api;
using Payments.Api.Payments;
using Payments.Api.Persistence;
using Payments.Api.Providers;
using Ticketing.BuildingBlocks;
using Ticketing.BuildingBlocks.Health;
using Ticketing.BuildingBlocks.Messaging;
using Ticketing.Contracts.Booking;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var connectionString = builder.Configuration.GetRequiredConnectionString("PaymentsDb");
builder.Services.AddDbContext<PaymentsDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres", tags: [HealthCheckExtensions.ReadinessTag]);
builder.Services.AddMessaging<PaymentsDbContext>(builder.Configuration, "payments")
    .Subscribe<OrderPlaced, OrderPlacedHandler>()
    .Subscribe<OrderCancelled, OrderCancelledHandler>()
    .Subscribe<RefundRequested, RefundRequestedHandler>();

builder.Services.AddScoped<PaymentService>();
builder.Services.AddSingleton<IPaymentProvider, SimulatedPaymentProvider>();

var app = builder.Build();

app.UseServiceDefaults();
app.MapControllers();

if (app.Environment.IsDevelopment())
    await app.ApplyMigrationsAsync<PaymentsDbContext>();

await app.RunAsync();
