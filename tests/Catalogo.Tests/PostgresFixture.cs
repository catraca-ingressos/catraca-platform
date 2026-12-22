using Catalogo.Api.Persistence;

using Npgsql;

using Testcontainers.PostgreSql;

namespace Catalogo.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        DataSource = NpgsqlDataSource.Create(ConnectionString);
        await ExecuteAsync(CatalogSchema.CreateTablesSql);
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _container.DisposeAsync();
    }

    public Task ResetAsync() => ExecuteAsync("truncate seats, sectors, events");

    public async Task InsertEventAsync(string name, DateTimeOffset startsAt, Guid? id = null)
    {
        await using var command = DataSource.CreateCommand(
            "insert into events (id, name, venue, starts_at) values (@id, @name, 'Main Arena', @startsAt)");
        command.Parameters.AddWithValue("id", id ?? Guid.NewGuid());
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("startsAt", startsAt);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<Guid[]> InsertSeatsAsync(Guid eventId, int count, string status = "available")
    {
        var sectorId = Guid.NewGuid();
        await using (var sector = DataSource.CreateCommand(
            "insert into sectors (id, event_id, name, price_in_cents) values (@id, @eventId, 'Premium', 10000)"))
        {
            sector.Parameters.AddWithValue("id", sectorId);
            sector.Parameters.AddWithValue("eventId", eventId);
            await sector.ExecuteNonQueryAsync();
        }

        var seatIds = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        await using var seats = DataSource.CreateCommand("""
            insert into seats (id, sector_id, row, number, status)
            select id, @sectorId, 'A', ordinality, @status
            from unnest(@seatIds) with ordinality as seat(id, ordinality)
            """);
        seats.Parameters.AddWithValue("sectorId", sectorId);
        seats.Parameters.AddWithValue("status", status);
        seats.Parameters.AddWithValue("seatIds", seatIds);
        await seats.ExecuteNonQueryAsync();
        return seatIds;
    }

    public async Task SetSeatStatusAsync(Guid seatId, string status)
    {
        await using var command = DataSource.CreateCommand("update seats set status = @status where id = @id");
        command.Parameters.AddWithValue("id", seatId);
        command.Parameters.AddWithValue("status", status);
        await command.ExecuteNonQueryAsync();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}