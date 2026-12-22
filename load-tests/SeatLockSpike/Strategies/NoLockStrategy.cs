using Npgsql;

namespace SeatLockSpike.Strategies;

// Negative control: proves the harness detects overbooking when nothing serializes the requests.
public sealed class NoLockStrategy(NpgsqlDataSource dataSource) : ISeatLockStrategy
{
    public string Name => "no-lock";

    public async Task<bool> TryReserveSeatAsync(Guid seatId, Guid buyerId)
    {
        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync();

        string? status = await ReservationCommands.GetSeatStatusAsync(connection, null, seatId, isLockingRow: false);
        if (status != "available")
        {
            return false;
        }

        Guid reservationId = Guid.NewGuid();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();
        await ReservationCommands.HoldSeatAsync(connection, transaction, seatId, reservationId, isOnlyIfAvailable: false);
        await ReservationCommands.InsertReservationAsync(connection, transaction, reservationId, seatId, buyerId);
        await transaction.CommitAsync();
        return true;
    }
}