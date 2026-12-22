using Npgsql;

namespace SeatLockSpike.Strategies;

public sealed class SelectForUpdateStrategy(NpgsqlDataSource dataSource) : ISeatLockStrategy
{
    public string Name => "postgres-select-for-update";

    public async Task<bool> TryReserveSeatAsync(Guid seatId, Guid buyerId)
    {
        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();

        string? status = await ReservationCommands.GetSeatStatusAsync(connection, transaction, seatId, isLockingRow: true);
        if (status != "available")
        {
            await transaction.RollbackAsync();
            return false;
        }

        Guid reservationId = Guid.NewGuid();
        await ReservationCommands.HoldSeatAsync(connection, transaction, seatId, reservationId, isOnlyIfAvailable: false);
        await ReservationCommands.InsertReservationAsync(connection, transaction, reservationId, seatId, buyerId);
        await transaction.CommitAsync();
        return true;
    }
}