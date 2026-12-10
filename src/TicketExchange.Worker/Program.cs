using StackExchange.Redis;
using TicketExchange.Worker.Hubs;
using TicketExchange.Worker.Services;
using TicketExchange.Shared;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);

// --- Redis ---
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var config = ConfigurationOptions.Parse(
        builder.Configuration.GetValue<string>("Redis:ConnectionString") ?? "localhost:6379"
    );
    config.AbortOnConnectFail = false;
    config.ConnectRetry = 5;
    config.ConnectTimeout = 5000;
    return ConnectionMultiplexer.Connect(config);
});

// --- Services ---
builder.Services.AddSingleton<RedlockService>();
builder.Services.AddSingleton<BookingProcessor>();
builder.Services.AddSingleton<TelemetryBroadcaster>();
builder.Services.AddHostedService<TicketExchange.Worker.Services.StreamConsumer>();

// --- SignalR ---
builder.Services.AddSignalR();

// --- CORS for dashboard ---
// Origins come from Cors:AllowedOrigins (env: Cors__AllowedOrigins__0, __1, ...).
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length == 0)
{
    throw new InvalidOperationException(
        "Cors:AllowedOrigins is not configured. Set Cors__AllowedOrigins__0 (and __1, ...).");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Dashboard", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

app.UseCors("Dashboard");

// --- Prometheus metrics endpoint ---
app.UseHttpMetrics();
app.MapMetrics();

// --- SignalR hub ---
app.MapHub<TelemetryHub>(Constants.TelemetryHubPath);

// --- Health check ---
app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    service = "TicketExchange.Worker",
    timestamp = DateTimeOffset.UtcNow
}));

app.Urls.Add("http://0.0.0.0:5200");

app.Run();
