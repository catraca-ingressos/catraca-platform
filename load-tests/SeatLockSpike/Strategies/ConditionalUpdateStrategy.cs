using Npgsql;

namespace SeatLockSpike.Strategies;

public sealed class ConditionalUpdateStrategy(NpgsqlDataSource dataSource) : ISeatLockStrategy
{
    public string Name => "postgres-conditional-update";

    public async Task<bool> TryReserveSeatAsync(Guid seatId, Guid buyerId)
    {
        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();

        Guid reservationId = Guid.NewGuid();
        int heldSeats = await ReservationCommands.HoldSeatAsync(
            connection, transaction, seatId, reservationId, isOnlyIfAvailable: true);
        if (heldSeats == 0)
        {
            await transaction.RollbackAsync();
            return false;
        }

        await ReservationCommands.InsertReservationAsync(connection, transaction, reservationId, seatId, buyerId);
        await transaction.CommitAsync();
        return true;
    }
}