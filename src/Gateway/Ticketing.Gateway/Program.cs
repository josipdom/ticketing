using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services));

builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseSerilogRequestLogging();

// The gateway serves the Blazor app and proxies the APIs from one origin, so the browser needs no CORS.
app.UseWebSockets();

app.MapStaticAssets();
app.MapHealthChecks("/health/live");
app.MapReverseProxy();
app.MapFallbackToFile("index.html");

await app.RunAsync();
