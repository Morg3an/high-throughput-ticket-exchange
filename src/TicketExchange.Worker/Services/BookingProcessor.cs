using System.Diagnostics;
using Npgsql;
using TicketExchange.Worker.Models;

namespace TicketExchange.Worker.Services;

/// <summary>
/// Executes the atomic booking logic against PostgreSQL.
/// Calls the attempt_booking() PL/pgSQL function which uses
/// SELECT ... FOR UPDATE SKIP LOCKED as the final safety net.
/// </summary>
public sealed class BookingProcessor
{
    private readonly string _connectionString;
    private readonly ILogger<BookingProcessor> _logger;

    public BookingProcessor(IConfiguration config, ILogger<BookingProcessor> logger)
    {
        var connectionString = config.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Postgres is not configured. Set ConnectionStrings__Postgres or use dotnet user-secrets.");
        }

        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Attempts to book a ticket by calling the PostgreSQL attempt_booking() function.
    /// This function handles row-level locking internally.
    /// </summary>
    public async Task<BookingResult> ProcessBookingAsync(
        string trackingId, int categoryId, string userId)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new NpgsqlCommand(
                "SELECT result_status, result_seat_number FROM attempt_booking(@trackingId, @categoryId, @userId)",
                conn
            );

            cmd.Parameters.AddWithValue("trackingId", Guid.Parse(trackingId));
            cmd.Parameters.AddWithValue("categoryId", categoryId);
            cmd.Parameters.AddWithValue("userId", userId);

            await using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                var status = reader.GetString(0);
                var seatNumber = reader.GetInt32(1);

                sw.Stop();

                _logger.LogInformation(
                    "Booking {TrackingId}: {Status} (seat={Seat}, time={Ms}ms)",
                    trackingId, status, seatNumber, sw.ElapsedMilliseconds);

                return new BookingResult
                {
                    TrackingId = trackingId,
                    Status = status,
                    SeatNumber = seatNumber,
                    UserId = userId,
                    CategoryId = categoryId,
                    ProcessingTimeMs = sw.ElapsedMilliseconds
                };
            }

            sw.Stop();
            _logger.LogError("No result returned from attempt_booking for {TrackingId}", trackingId);

            return new BookingResult
            {
                TrackingId = trackingId,
                Status = "rejected",
                SeatNumber = 0,
                UserId = userId,
                CategoryId = categoryId,
                ProcessingTimeMs = sw.ElapsedMilliseconds
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Database error processing booking {TrackingId}", trackingId);

            return new BookingResult
            {
                TrackingId = trackingId,
                Status = "rejected",
                SeatNumber = 0,
                UserId = userId,
                CategoryId = categoryId,
                ProcessingTimeMs = sw.ElapsedMilliseconds
            };
        }
    }

    /// <summary>
    /// Returns the number of available seats for a category.
    /// </summary>
    public async Task<int> GetAvailableSeatsAsync(int categoryId)
    {
        try
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new NpgsqlCommand(
                @"SELECT tc.total_seats - COUNT(b.id)
                  FROM ticket_categories tc
                  LEFT JOIN bookings b ON b.category_id = tc.id
                  WHERE tc.id = @categoryId
                  GROUP BY tc.total_seats",
                conn
            );

            cmd.Parameters.AddWithValue("categoryId", categoryId);
            var result = await cmd.ExecuteScalarAsync();
            return result != null ? Convert.ToInt32(result) : 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting available seats for category {CategoryId}", categoryId);
            return 0;
        }
    }
}
