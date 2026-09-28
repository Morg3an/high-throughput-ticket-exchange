using StackExchange.Redis;

namespace TicketExchange.Api.Services;

/// <summary>
/// Pushes ticket requests onto a Redis Stream.
/// This is a fire-and-forget producer -- it never waits for the booking result.
/// The stream acts as a durable queue consumed by the worker nodes.
/// </summary>
public sealed class RedisStreamProducer
{
    private readonly IConnectionMultiplexer _redis;

    public RedisStreamProducer(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    /// <summary>
    /// Enqueues a ticket request onto the Redis Stream.
    /// Returns immediately after the XADD command succeeds.
    /// </summary>
    public async Task<string> EnqueueAsync(string trackingId, int categoryId, string userId)
    {
        var db = _redis.GetDatabase();

        var messageId = await db.StreamAddAsync(
            TicketExchange.Shared.RedisKeys.TicketRequestStream,
            new NameValueEntry[]
            {
                new("tracking_id", trackingId),
                new("category_id", categoryId.ToString()),
                new("user_id", userId),
                new("timestamp", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString())
            }
        );

        // Set initial status in Redis for polling
        await db.StringSetAsync(
            TicketExchange.Shared.RedisKeys.BookingStatus(trackingId),
            "queued",
            TimeSpan.FromMinutes(30)
        );

        // Increment the total requests counter for metrics
        await db.StringIncrementAsync(TicketExchange.Shared.RedisKeys.MetricsRequestsTotal);

        return messageId!;
    }
}
