using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;
using TicketExchange.Shared;
using TicketExchange.Worker.Hubs;
using TicketExchange.Worker.Models;

namespace TicketExchange.Worker.Services;

/// <summary>
/// Broadcasts telemetry metrics to the dashboard via SignalR.
/// Aggregates counters from Redis and worker state into TelemetryEvent objects.
/// </summary>
public sealed class TelemetryBroadcaster
{
    private readonly IHubContext<TelemetryHub> _hubContext;
    private readonly IConnectionMultiplexer _redis;
    private readonly BookingProcessor _bookingProcessor;
    private readonly ILogger<TelemetryBroadcaster> _logger;

    // In-memory counters (per-worker, aggregated via Redis for cross-worker)
    private int _lockAcquisitions;
    private int _lockFailures;
    private int _totalSuccesses;
    private int _totalRejections;
    private long _lastRequestCount;
    private DateTime _lastRpsCheck = DateTime.UtcNow;

    public TelemetryBroadcaster(
        IHubContext<TelemetryHub> hubContext,
        IConnectionMultiplexer redis,
        BookingProcessor bookingProcessor,
        ILogger<TelemetryBroadcaster> logger)
    {
        _hubContext = hubContext;
        _redis = redis;
        _bookingProcessor = bookingProcessor;
        _logger = logger;
    }

    public void RecordLockAcquisition() => Interlocked.Increment(ref _lockAcquisitions);
    public void RecordLockFailure() => Interlocked.Increment(ref _lockFailures);
    public void RecordSuccess() => Interlocked.Increment(ref _totalSuccesses);
    public void RecordRejection() => Interlocked.Increment(ref _totalRejections);

    /// <summary>
    /// Broadcasts current metrics snapshot to all connected dashboard clients.
    /// </summary>
    public async Task BroadcastMetricsAsync(string? detail = null)
    {
        try
        {
            var db = _redis.GetDatabase();

            // Get queue depth (pending messages in the stream)
            var streamLength = await db.StreamLengthAsync(RedisKeys.TicketRequestStream);

            // Get available seats
            var availableSeats = await _bookingProcessor.GetAvailableSeatsAsync(1); // VIP category

            // Calculate RPS
            var now = DateTime.UtcNow;
            var elapsed = (now - _lastRpsCheck).TotalSeconds;
            var currentRequestCount = (long)await db.StringGetAsync(RedisKeys.MetricsRequestsTotal);
            var rps = elapsed > 0 ? (currentRequestCount - _lastRequestCount) / elapsed : 0;
            _lastRequestCount = currentRequestCount;
            _lastRpsCheck = now;

            var telemetry = new TelemetryEvent
            {
                Type = detail != null ? "lock_event" : "metrics",
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                TicketsAvailable = availableSeats,
                QueueDepth = (int)streamLength,
                TotalRejections = _totalRejections,
                TotalSuccesses = _totalSuccesses,
                LockAcquisitions = _lockAcquisitions,
                LockFailures = _lockFailures,
                RequestsPerSecond = Math.Round(rps, 2),
                Detail = detail
            };

            await _hubContext.Clients.All.SendAsync("ReceiveTelemetry", telemetry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to broadcast telemetry");
        }
    }
}
