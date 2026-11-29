using Booking.Api;
using Booking.Api.Errors;
using Booking.Api.Realtime;
using Booking.Application;
using Booking.Application.Abstractions;
using Booking.Application.Holds;
using Booking.Application.Orders;
using Booking.Infrastructure;
using Booking.Infrastructure.Persistence;
using StackExchange.Redis;
using Ticketing.BuildingBlocks;
using Ticketing.BuildingBlocks.Health;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddBookingRateLimiting();
builder.Services.Configure<HoldOptions>(builder.Configuration.GetSection(HoldOptions.SectionName));
builder.Services.Configure<OrderOptions>(builder.Configuration.GetSection(OrderOptions.SectionName));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// The Redis backplane forwards hub messages between instances, so a client connected to
// instance A sees a seat that was held through instance B.
var redis = builder.Configuration.GetRequiredConnectionString("Redis");
builder.Services.AddSignalR().AddStackExchangeRedis(redis, options =>
    options.Configuration.ChannelPrefix = RedisChannel.Literal("booking"));
builder.Services.AddHealthChecks().AddRedis(redis, name: "redis", tags: [HealthCheckExtensions.ReadinessTag]);
builder.Services.AddSingleton<ISeatNotifier, SignalRSeatNotifier>();

var app = builder.Build();

app.UseServiceDefaults();
app.UseRateLimiter();
app.MapControllers();
app.MapHub<SeatHub>(SeatHub.Path);

if (app.Environment.IsDevelopment())
    await app.ApplyMigrationsAsync<BookingDbContext>();

await app.RunAsync();

public partial class Program;
