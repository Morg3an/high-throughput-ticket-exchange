namespace TicketExchange.Worker.Models;

/// <summary>
/// Result of a booking attempt, returned by the BookingProcessor.
/// </summary>
public sealed record BookingResult
{
    public string TrackingId { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public int SeatNumber { get; init; }
    public string UserId { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public long ProcessingTimeMs { get; init; }
}
