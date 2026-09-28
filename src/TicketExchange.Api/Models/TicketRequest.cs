namespace TicketExchange.Api.Models;

/// <summary>
/// Inbound request body for a ticket purchase attempt.
/// </summary>
public sealed record TicketRequest
{
    public int CategoryId { get; init; }
    public string? UserId { get; init; }
}
