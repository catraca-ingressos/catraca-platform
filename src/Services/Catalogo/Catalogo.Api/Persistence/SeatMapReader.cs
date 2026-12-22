using Catalogo.Domain;

using Npgsql;

namespace Catalogo.Api.Persistence;

public sealed class SeatMapReader(NpgsqlDataSource dataSource)
{
    /// <returns>The seats of the event, or null when the event does not exist.</returns>
    public async Task<IReadOnlyList<SeatMapEntry>?> GetSeatsAsync(Guid eventId, CancellationToken cancellationToken)
    {
        // One query for event existence and seats: a left join keeps the event row even when it has no seats.
        // Status is never cached, so a reservation written by Reservas shows up on the next call.
        await using var command = dataSource.CreateCommand("""
            select s.id, s.sector_id, sec.name, s.row, s.number, s.status
            from events e
            left join sectors sec on sec.event_id = e.id
            left join seats s on s.sector_id = sec.id
            where e.id = @eventId
            order by sec.name, s.row, s.number
            """);
        command.Parameters.AddWithValue("eventId", eventId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var entries = new List<SeatMapEntry>();
        var eventExists = false;
        while (await reader.ReadAsync(cancellationToken))
        {
            eventExists = true;
            if (reader.IsDBNull(0))
                continue;

            entries.Add(new SeatMapEntry(
                new Seat(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(3), reader.GetInt32(4)),
                reader.GetString(2),
                ToSeatStatus(reader.GetString(5))));
        }

        return eventExists ? entries : null;
    }

    private static SeatStatus ToSeatStatus(string databaseStatus) => databaseStatus switch
    {
        "available" => SeatStatus.Available,
        "held" => SeatStatus.Reserved,
        "sold" => SeatStatus.Sold,
        _ => throw new InvalidOperationException($"Unknown seat status '{databaseStatus}'.")
    };
}
