using Npgsql;

namespace SeatLockSpike;

public sealed class SpikeDatabase(NpgsqlDataSource dataSource)
{
    public const string SchemaName = "seat_lock_spike";

    private const string CreateSchemaSql = $"""
        drop schema if exists {SchemaName} cascade;
        create schema {SchemaName};
        create table {SchemaName}.seats (
            id uuid primary key,
            status text not null,
            reservation_id uuid null
        );
        create table {SchemaName}.reservations (
            id uuid primary key,
            seat_id uuid not null references {SchemaName}.seats (id),
            buyer_id uuid not null,
            expires_at timestamptz not null
        );
        create index ix_reservations_seat_id on {SchemaName}.reservations (seat_id);
        """;

    public async Task CreateSchemaAsync()
    {
        await using NpgsqlCommand command = dataSource.CreateCommand(CreateSchemaSql);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DropSchemaAsync()
    {
        await using NpgsqlCommand command = dataSource.CreateCommand($"drop schema if exists {SchemaName} cascade");
        await command.ExecuteNonQueryAsync();
    }

    public async Task<Guid> CreateAvailableSeatAsync()
    {
        Guid seatId = Guid.NewGuid();
        await using NpgsqlCommand command = dataSource.CreateCommand(
            $"insert into {SchemaName}.seats (id, status) values ($1, 'available')");
        command.Parameters.AddWithValue(seatId);
        await command.ExecuteNonQueryAsync();
        return seatId;
    }

    public async Task<int> CountReservationsAsync(Guid seatId)
    {
        await using NpgsqlCommand command = dataSource.CreateCommand(
            $"select count(*) from {SchemaName}.reservations where seat_id = $1");
        command.Parameters.AddWithValue(seatId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<string> GetServerVersionAsync()
    {
        await using NpgsqlCommand command = dataSource.CreateCommand("show server_version");
        return (string)(await command.ExecuteScalarAsync())!;
    }
}