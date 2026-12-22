namespace SeatLockSpike.Strategies;

public interface ISeatLockStrategy
{
    string Name { get; }

    Task<bool> TryReserveSeatAsync(Guid seatId, Guid buyerId);
}