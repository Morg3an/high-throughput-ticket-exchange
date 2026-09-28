using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = Constants.JwtIssuer,
            ValidAudience = Constants.JwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(Constants.JwtSecretKey)
            )
        };
    });

builder.Services.AddAuthorization();

// --- CORS for dashboard ---
builder.Services.AddCors(options =>
{
    options.AddPolicy("Dashboard", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://localhost:3000")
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
    app.MapGet("/api/dev/token", () =>
    {
        var tokenHandler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(Constants.JwtSecretKey);
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity(new[]
            {
                new System.Security.Claims.Claim("sub", Guid.NewGuid().ToString()),
                new System.Security.Claims.Claim("name", "load-test-user")
            }),
            Expires = DateTime.UtcNow.AddHours(24),
            Issuer = Constants.JwtIssuer,
            Audience = Constants.JwtAudience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature
            )
        };
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return Results.Ok(new { token = tokenHandler.WriteToken(token) });
    })
    .WithName("GenerateDevToken")
    .WithTags("Dev")
    .AllowAnonymous();
}

app.Urls.Add("http://0.0.0.0:5100");

app.Run();
