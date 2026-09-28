using TicketExchange.Api.Models;
using TicketExchange.Api.Services;
using StackExchange.Redis;
using Prometheus;

namespace TicketExchange.Api.Endpoints;

/// <summary>
/// Ticket ingestion endpoints. These do ZERO business logic.
/// They validate the request, enqueue to Redis, and return 202 Accepted.
/// </summary>
public static class TicketEndpoints
{
    private static readonly Counter RequestsReceived = Metrics.CreateCounter(
        "tickex_requests_total",
        "Total ticket requests received by the ingestion API"
    );

    private static readonly Histogram RequestDuration = Metrics.CreateHistogram(
        "tickex_ingestion_duration_seconds",
        "Time spent processing ingestion (validation + XADD)",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.0001, 2, 15)
        }
    );

    public static void MapTicketEndpoints(this WebApplication app)
    {
        app.MapPost("/api/tickets/request", async (
            TicketRequest request,
            RedisStreamProducer producer,
            HttpContext context) =>
        {
            using (RequestDuration.NewTimer())
            {
                // Validate
                if (request.CategoryId <= 0)
                    return Results.BadRequest(new { error = "Invalid category ID" });

                var userId = request.UserId ?? context.User.FindFirst("sub")?.Value ?? "anonymous";

                // Generate tracking ID
                var trackingId = Guid.NewGuid().ToString();

                // Fire into Redis Stream -- non-blocking
                await producer.EnqueueAsync(trackingId, request.CategoryId, userId);

                RequestsReceived.Inc();

                // Return 202 Accepted immediately -- the worker will process it
                return Results.Accepted($"/api/tickets/status/{trackingId}", new TicketResponse
                {
                    TrackingId = trackingId,
                    Status = "queued",
                    Message = "Request accepted and queued for processing"
                });
            }
        })
        .WithName("RequestTicket")
        .WithTags("Tickets")
        .RequireAuthorization();

        app.MapGet("/api/tickets/status/{trackingId}", async (
            string trackingId,
            IConnectionMultiplexer redis) =>
        {
            var db = redis.GetDatabase();
            var status = await db.StringGetAsync(
                TicketExchange.Shared.RedisKeys.BookingStatus(trackingId)
            );

            if (status.IsNullOrEmpty)
                return Results.NotFound(new { error = "Tracking ID not found" });

            return Results.Ok(new TicketResponse
            {
                TrackingId = trackingId,
                Status = status.ToString(),
                Message = status.ToString() switch
                {
                    "queued" => "Your request is in the queue",
                    "processing" => "A worker is processing your request",
                    "confirmed" => "Booking confirmed",
                    "rejected" => "No seats available",
                    _ => "Unknown status"
                }
            });
        })
        .WithName("CheckTicketStatus")
        .WithTags("Tickets");
    }
}
