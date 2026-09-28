namespace TicketExchange.Shared;

/// <summary>
/// Application-wide constants shared between services.
/// </summary>
public static class Constants
{
    public const string JwtSecretKey = "TicketExchange_SuperSecret_Key_That_Is_Long_Enough_For_HS256!";
    public const string JwtIssuer = "TicketExchange";
    public const string JwtAudience = "TicketExchange.Api";

    public const int RedlockExpirySeconds = 10;
    public const int RedlockRetryCount = 3;
    public const int RedlockRetryDelayMs = 200;

    public const int MaxConnectionPoolSize = 100;

    public const string TelemetryHubPath = "/hubs/telemetry";
}
