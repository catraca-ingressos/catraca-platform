using Catalogo.Domain;

namespace Catalogo.Api.Persistence;

public sealed record SeatMapEntry(Seat Seat, string SectorName, SeatStatus Status);
