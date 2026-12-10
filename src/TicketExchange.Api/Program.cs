using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using TicketExchange.Api.Endpoints;
using TicketExchange.Api.Services;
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

builder.Services.AddSingleton<RedisStreamProducer>();

// --- JWT Authentication ---
// Settings come from the "Jwt" section (env: Jwt__SigningKey, Jwt__Issuer, Jwt__Audience).
// Validated at startup; error messages never include the configured values.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.SigningKey),
        "Jwt:SigningKey is not configured. Set Jwt__SigningKey or use dotnet user-secrets.")
    .Validate(o => string.IsNullOrWhiteSpace(o.SigningKey)
            || Encoding.UTF8.GetByteCount(o.SigningKey) >= JwtOptions.MinSigningKeyBytes,
        $"Jwt:SigningKey must be at least {JwtOptions.MinSigningKeyBytes} bytes.")
    .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer is not configured.")
    .Validate(o => !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Audience is not configured.")
    .ValidateOnStart();

builder.Services.AddSingleton<JwtTokenGenerator>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();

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

// --- Middleware pipeline ---
app.UseCors("Dashboard");
app.UseAuthentication();
app.UseAuthorization();

// --- Prometheus metrics endpoint ---
app.UseHttpMetrics();
app.MapMetrics();

// --- Map endpoints ---
app.MapTicketEndpoints();
app.MapHealthEndpoints();

// --- Token generator endpoint (development only) ---
if (app.Environment.IsDevelopment())
{
    app.MapGet("/api/dev/token", (JwtTokenGenerator tokens) =>
        Results.Ok(new { token = tokens.GenerateToken(Guid.NewGuid().ToString(), "load-test-user") }))
    .WithName("GenerateDevToken")
    .WithTags("Dev")
    .AllowAnonymous();
}

app.Urls.Add("http://0.0.0.0:5100");

app.Run();
