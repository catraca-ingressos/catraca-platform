using Catalogo.Api.Persistence;
using Catalogo.Domain;

namespace Catalogo.Api.Endpoints;

public sealed record EventResponse(Guid Id, string Name, string Venue, DateTimeOffset StartsAt)
{
    public static EventResponse From(Event catalogEvent) =>
        new(catalogEvent.Id, catalogEvent.Name, catalogEvent.Venue, catalogEvent.StartsAt);
}

public sealed record EventPageResponse(IReadOnlyList<EventResponse> Items, string? NextCursor);

public sealed record SeatResponse(Guid Id, Guid SectorId, string SectorName, string Row, int Number, string Status)
{
    public static SeatResponse From(SeatMapEntry entry) =>
        new(entry.Seat.Id, entry.Seat.SectorId, entry.SectorName, entry.Seat.Row, entry.Seat.Number, ToText(entry.Status));

    private static string ToText(SeatStatus status) => status switch
    {
        SeatStatus.Available => "available",
        SeatStatus.Reserved => "reserved",
        SeatStatus.Sold => "sold",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}

public sealed record SeatMapResponse(Guid EventId, IReadOnlyList<SeatResponse> Seats);