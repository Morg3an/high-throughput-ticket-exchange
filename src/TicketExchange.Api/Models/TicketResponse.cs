namespace TicketExchange.Api.Models;

/// <summary>
/// Response body returned immediately to the caller with a tracking ID.
/// The actual booking result is resolved asynchronously by the worker.
/// </summary>
public sealed record TicketResponse
{
    public string TrackingId { get; init; } = string.Empty;
    public string Status { get; init; } = "queued";
    public string Message { get; init; } = string.Empty;
}
