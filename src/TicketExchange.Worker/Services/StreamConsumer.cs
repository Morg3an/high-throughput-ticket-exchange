using StackExchange.Redis;
using TicketExchange.Shared;
using Prometheus;

namespace TicketExchange.Worker.Services;

/// <summary>
/// Background service that consumes ticket requests from the Redis Stream
/// using consumer groups (XREADGROUP). For each message:
/// 
/// 1. Acquire a Redlock on the ticket category
/// 2. Call the BookingProcessor (PostgreSQL with FOR UPDATE SKIP LOCKED)
/// 3. Update the booking status in Redis
/// 4. Broadcast telemetry via SignalR
/// 5. Release the Redlock
/// 6. Acknowledge the message (XACK)
/// 
/// Consumer groups ensure each message is processed by exactly one worker,
/// even when multiple worker instances are running.
/// </summary>
public sealed class StreamConsumer : BackgroundService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly RedlockService _redlock;
    private readonly BookingProcessor _bookingProcessor;
    private readonly TelemetryBroadcaster _telemetry;
    private readonly ILogger<StreamConsumer> _logger;
    private readonly string _consumerId;

    // Prometheus metrics
    private static readonly Counter BookingsProcessed = Metrics.CreateCounter(
        "tickex_bookings_processed_total",
        "Total bookings processed by workers",
        new CounterConfiguration { LabelNames = new[] { "status" } }
    );

    private static readonly Counter LockAttempts = Metrics.CreateCounter(
        "tickex_lock_acquisitions_total",
        "Total lock acquisition attempts"
    );

    private static readonly Counter LockFailuresMetric = Metrics.CreateCounter(
        "tickex_lock_failures_total",
        "Total lock acquisition failures"
    );

    private static readonly Histogram BookingDuration = Metrics.CreateHistogram(
        "tickex_booking_duration_seconds",
        "Time to process a single booking",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.001, 2, 12)
        }
    );

    private static readonly Gauge QueueDepthGauge = Metrics.CreateGauge(
        "tickex_queue_depth",
        "Current depth of the ticket request queue"
    );

    private static readonly Gauge TicketsAvailableGauge = Metrics.CreateGauge(
        "tickex_tickets_available",
        "Number of tickets currently available"
    );

    private static readonly Counter RejectionsTotal = Metrics.CreateCounter(
        "tickex_rejections_total",
        "Total booking rejections"
    );

    public StreamConsumer(
        IConnectionMultiplexer redis,
        RedlockService redlock,
        BookingProcessor bookingProcessor,
        TelemetryBroadcaster telemetry,
        ILogger<StreamConsumer> logger)
    {
        _redis = redis;
        _redlock = redlock;
        _bookingProcessor = bookingProcessor;
        _telemetry = telemetry;
        _logger = logger;
        _consumerId = $"worker-{Environment.MachineName}-{Guid.NewGuid().ToString()[..8]}";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Stream consumer starting: {ConsumerId}", _consumerId);

        var db = _redis.GetDatabase();

        // Ensure the consumer group exists
        try
        {
            await db.StreamCreateConsumerGroupAsync(
                RedisKeys.TicketRequestStream,
                RedisKeys.ConsumerGroup,
                StreamPosition.NewMessages,
                createStream: true
            );
            _logger.LogInformation("Consumer group created: {Group}", RedisKeys.ConsumerGroup);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
        {
            // Group already exists -- this is expected when multiple workers start
            _logger.LogDebug("Consumer group already exists: {Group}", RedisKeys.ConsumerGroup);
        }

        // Main processing loop
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Read from stream with consumer group
                var entries = await db.StreamReadGroupAsync(
                    RedisKeys.TicketRequestStream,
                    RedisKeys.ConsumerGroup,
                    _consumerId,
                    count: 10, // Process in batches of 10
                    noAck: false
                );

                if (entries.Length == 0)
                {
                    // No messages -- update queue depth and wait
                    var depth = await db.StreamLengthAsync(RedisKeys.TicketRequestStream);
                    QueueDepthGauge.Set(depth);
                    await Task.Delay(50, stoppingToken); // 50ms poll interval
                    continue;
                }

                foreach (var entry in entries)
                {
                    await ProcessEntryAsync(db, entry, stoppingToken);
                }

                // Broadcast metrics after each batch
                await _telemetry.BroadcastMetricsAsync();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in stream consumer loop");
                await Task.Delay(1000, stoppingToken); // Back off on error
            }
        }

        _logger.LogInformation("Stream consumer stopping: {ConsumerId}", _consumerId);
    }

    private async Task ProcessEntryAsync(IDatabase db, StreamEntry entry, CancellationToken ct)
    {
        using var timer = BookingDuration.NewTimer();

        var trackingId = entry["tracking_id"].ToString();
        var categoryId = int.Parse(entry["category_id"].ToString());
        var userId = entry["user_id"].ToString();

        _logger.LogDebug("Processing: {TrackingId} (category={CategoryId})", trackingId, categoryId);

        // Update status to "processing"
        await db.StringSetAsync(
            RedisKeys.BookingStatus(trackingId),
            "processing",
            TimeSpan.FromMinutes(30)
        );

        // Step 1: Acquire distributed lock
        var lockKey = RedisKeys.CategoryLock(categoryId);
        var lockExpiry = TimeSpan.FromSeconds(Constants.RedlockExpirySeconds);
        var lockToken = await _redlock.AcquireLockAsync(lockKey, lockExpiry);

        LockAttempts.Inc();

        if (lockToken == null)
        {
            // Lock acquisition failed -- reject
            LockFailuresMetric.Inc();
            _telemetry.RecordLockFailure();

            await db.StringSetAsync(
                RedisKeys.BookingStatus(trackingId),
                "rejected",
                TimeSpan.FromMinutes(30)
            );

            await db.StringIncrementAsync(RedisKeys.MetricsRejections);
            RejectionsTotal.Inc();
            BookingsProcessed.WithLabels("rejected").Inc();
            _telemetry.RecordRejection();

            await _telemetry.BroadcastMetricsAsync(
                $"LOCK_FAIL | {trackingId} | category={categoryId}"
            );

            // Acknowledge the message even on rejection
            await db.StreamAcknowledgeAsync(
                RedisKeys.TicketRequestStream,
                RedisKeys.ConsumerGroup,
                entry.Id
            );

            return;
        }

        _telemetry.RecordLockAcquisition();

        try
        {
            // Step 2: Process booking via PostgreSQL (FOR UPDATE SKIP LOCKED)
            var result = await _bookingProcessor.ProcessBookingAsync(trackingId, categoryId, userId);

            // Step 3: Update status in Redis
            await db.StringSetAsync(
                RedisKeys.BookingStatus(trackingId),
                result.Status,
                TimeSpan.FromMinutes(30)
            );

            // Step 4: Update metrics
            if (result.Status == "confirmed")
            {
                await db.StringIncrementAsync(RedisKeys.MetricsSuccesses);
                BookingsProcessed.WithLabels("confirmed").Inc();
                _telemetry.RecordSuccess();

                var available = await _bookingProcessor.GetAvailableSeatsAsync(categoryId);
                TicketsAvailableGauge.Set(available);

                await _telemetry.BroadcastMetricsAsync(
                    $"CONFIRMED | {trackingId} | seat={result.SeatNumber} | {result.ProcessingTimeMs}ms"
                );
            }
            else
            {
                await db.StringIncrementAsync(RedisKeys.MetricsRejections);
                RejectionsTotal.Inc();
                BookingsProcessed.WithLabels("rejected").Inc();
                _telemetry.RecordRejection();

                await _telemetry.BroadcastMetricsAsync(
                    $"REJECTED | {trackingId} | category={categoryId} | {result.ProcessingTimeMs}ms"
                );
            }
        }
        finally
        {
            // Step 5: Always release the lock
            await _redlock.ReleaseLockAsync(lockKey, lockToken);

            // Step 6: Acknowledge the message
            await db.StreamAcknowledgeAsync(
                RedisKeys.TicketRequestStream,
                RedisKeys.ConsumerGroup,
                entry.Id
            );
        }

        // Update queue depth
        var currentDepth = await db.StreamLengthAsync(RedisKeys.TicketRequestStream);
        QueueDepthGauge.Set(currentDepth);
    }
}
