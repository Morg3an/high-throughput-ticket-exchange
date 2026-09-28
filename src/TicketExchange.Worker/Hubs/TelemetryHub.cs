using Microsoft.AspNetCore.SignalR;
using TicketExchange.Worker.Models;

namespace TicketExchange.Worker.Hubs;

/// <summary>
/// SignalR hub for real-time telemetry broadcast to the React dashboard.
/// Workers push metrics here; connected dashboard clients receive them instantly.
/// </summary>
public sealed class TelemetryHub : Hub
{
    private readonly ILogger<TelemetryHub> _logger;

    public TelemetryHub(ILogger<TelemetryHub> logger)
    {
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Dashboard client connected: {ConnectionId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation("Dashboard client disconnected: {ConnectionId}", Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Broadcasts a telemetry event to all connected dashboard clients.
    /// </summary>
    public async Task BroadcastTelemetry(TelemetryEvent telemetry)
    {
        await Clients.All.SendAsync("ReceiveTelemetry", telemetry);
    }
}
