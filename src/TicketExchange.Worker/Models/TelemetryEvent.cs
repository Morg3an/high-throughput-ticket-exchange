namespace TicketExchange.Worker.Models;

/// <summary>
/// Telemetry event broadcast to the dashboard via SignalR.
/// </summary>
public sealed record TelemetryEvent
{
    public string Type { get; init; } = string.Empty;
    public long Timestamp { get; init; }
    public int TicketsAvailable { get; init; }
    public int QueueDepth { get; init; }
    public int TotalRejections { get; init; }
    public int TotalSuccesses { get; init; }
    public int LockAcquisitions { get; init; }
    public int LockFailures { get; init; }
    public double RequestsPerSecond { get; init; }
    public string? Detail { get; init; }
}
