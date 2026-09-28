namespace TicketExchange.Shared;

/// <summary>
/// Redis key constants used across the API and Worker services.
/// Centralizing these prevents key mismatches between distributed components.
/// </summary>
public static class RedisKeys
{
    public const string TicketRequestStream = "stream:ticket_requests";
    public const string ConsumerGroup = "ticket_workers";
    public const string BookingStatusPrefix = "status:";
    public const string LockPrefix = "lock:category:";
    public const string MetricsQueueDepth = "metrics:queue_depth";
    public const string MetricsTicketsAvailable = "metrics:tickets_available";
    public const string MetricsRejections = "metrics:rejections";
    public const string MetricsSuccesses = "metrics:successes";
    public const string MetricsRequestsTotal = "metrics:requests_total";

    public static string BookingStatus(string trackingId) => $"{BookingStatusPrefix}{trackingId}";
    public static string CategoryLock(int categoryId) => $"{LockPrefix}{categoryId}";
}
