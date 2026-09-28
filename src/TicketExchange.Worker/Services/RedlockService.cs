using StackExchange.Redis;
using TicketExchange.Shared;

namespace TicketExchange.Worker.Services;

/// <summary>
/// Implements the Redlock distributed locking algorithm.
/// 
/// Redlock guarantees mutual exclusion across multiple worker processes:
/// 1. Generate a unique lock value (fence token)
/// 2. Try to SET key with NX (only if not exists) and PX (with expiry)
/// 3. If acquired, process the booking
/// 4. Release the lock only if the value matches (prevents releasing someone else's lock)
/// 
/// In a production multi-node Redis setup, you would acquire locks across N/2+1 nodes.
/// This implementation targets a single Redis instance, which is sufficient for our
/// demonstration while maintaining the correct algorithm semantics.
/// </summary>
public sealed class RedlockService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedlockService> _logger;

    public RedlockService(IConnectionMultiplexer redis, ILogger<RedlockService> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    /// <summary>
    /// Attempts to acquire a distributed lock for the given resource.
    /// Returns the lock value (fence token) on success, null on failure.
    /// </summary>
    public async Task<string?> AcquireLockAsync(string resource, TimeSpan expiry)
    {
        var db = _redis.GetDatabase();
        var lockValue = Guid.NewGuid().ToString();

        for (int attempt = 0; attempt < Constants.RedlockRetryCount; attempt++)
        {
            // SET resource lockValue NX PX expiryMs
            bool acquired = await db.StringSetAsync(
                resource,
                lockValue,
                expiry,
                When.NotExists
            );

            if (acquired)
            {
                _logger.LogDebug("Lock acquired: {Resource} with token {Token}", resource, lockValue);
                return lockValue;
            }

            // Wait before retry with jitter
            var jitter = Random.Shared.Next(0, Constants.RedlockRetryDelayMs);
            await Task.Delay(Constants.RedlockRetryDelayMs + jitter);
        }

        _logger.LogWarning("Failed to acquire lock after {Retries} attempts: {Resource}",
            Constants.RedlockRetryCount, resource);
        return null;
    }

    /// <summary>
    /// Releases a distributed lock, but only if the value matches the fence token.
    /// Uses a Lua script for atomicity (GET + DEL in one round-trip).
    /// </summary>
    public async Task<bool> ReleaseLockAsync(string resource, string lockValue)
    {
        var db = _redis.GetDatabase();

        // Lua script: atomic compare-and-delete
        // This prevents releasing a lock that was acquired by another worker
        // after our lock expired.
        const string luaScript = @"
            if redis.call('get', KEYS[1]) == ARGV[1] then
                return redis.call('del', KEYS[1])
            else
                return 0
            end";

        var result = await db.ScriptEvaluateAsync(
            luaScript,
            new RedisKey[] { resource },
            new RedisValue[] { lockValue }
        );

        var released = (int)result == 1;
        if (released)
        {
            _logger.LogDebug("Lock released: {Resource}", resource);
        }
        else
        {
            _logger.LogWarning("Lock release failed (token mismatch or expired): {Resource}", resource);
        }

        return released;
    }
}
