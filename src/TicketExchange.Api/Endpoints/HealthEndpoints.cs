namespace TicketExchange.Api.Endpoints;

/// <summary>
/// Health check endpoints for container orchestration and load balancer probes.
/// </summary>
public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/api/health", () => Results.Ok(new
        {
            status = "healthy",
            service = "TicketExchange.Api",
            timestamp = DateTimeOffset.UtcNow
        }))
        .WithName("HealthCheck")
        .WithTags("Health")
        .AllowAnonymous();
    }
}
