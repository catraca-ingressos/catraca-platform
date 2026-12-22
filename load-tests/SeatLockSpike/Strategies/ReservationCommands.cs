using Npgsql;

namespace SeatLockSpike.Strategies;

public static class ReservationCommands
{
    private const string Schema = SpikeDatabase.SchemaName;

    public static async Task<string?> GetSeatStatusAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid seatId, bool isLockingRow)
    {
        string lockClause = isLockingRow ? " for update" : "";
        await using NpgsqlCommand command = new(
            $"select status from {Schema}.seats where id = $1{lockClause}", connection, transaction);
        command.Parameters.AddWithValue(seatId);
        return (string?)await command.ExecuteScalarAsync();
    }

    public static async Task<int> HoldSeatAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid seatId, Guid reservationId, bool isOnlyIfAvailable)
    {
        string availabilityClause = isOnlyIfAvailable ? " and status = 'available'" : "";
        await using NpgsqlCommand command = new(
            $"update {Schema}.seats set status = 'held', reservation_id = $2 where id = $1{availabilityClause}",
            connection,
            transaction);
        command.Parameters.AddWithValue(seatId);
        command.Parameters.AddWithValue(reservationId);
        return await command.ExecuteNonQueryAsync();
    }

    public static async Task InsertReservationAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid reservationId, Guid seatId, Guid buyerId)
    {
        await using NpgsqlCommand command = new(
            $"""
            insert into {Schema}.reservations (id, seat_id, buyer_id, expires_at)
            values ($1, $2, $3, now() + interval '10 minutes')
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue(reservationId);
        command.Parameters.AddWithValue(seatId);
        command.Parameters.AddWithValue(buyerId);
        await command.ExecuteNonQueryAsync();
    }
}