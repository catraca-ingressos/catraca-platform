using System.Diagnostics;

using Npgsql;

using SeatLockSpike.Strategies;

namespace SeatLockSpike;

public enum AttemptOutcome
{
    Reserved,
    Rejected,
    Failed,
}

public sealed record AttemptResult(AttemptOutcome Outcome, TimeSpan Duration, string? ErrorDescription);

public sealed record RoundResult(IReadOnlyList<AttemptResult> Attempts, int PersistedReservations, TimeSpan WallTime)
{
    public int ReservedCount => Attempts.Count(attempt => attempt.Outcome == AttemptOutcome.Reserved);
}

public sealed class RoundRunner(SpikeDatabase database)
{
    public async Task<RoundResult> RunAsync(ISeatLockStrategy strategy, int requestCount)
    {
        Guid seatId = await database.CreateAvailableSeatAsync();
        TaskCompletionSource startSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<AttemptResult>[] attempts = Enumerable.Range(0, requestCount)
            .Select(_ => AttemptAsync(strategy, seatId, startSignal.Task))
            .ToArray();

        Stopwatch wallClock = Stopwatch.StartNew();
        startSignal.SetResult();
        AttemptResult[] results = await Task.WhenAll(attempts);
        wallClock.Stop();

        int persistedReservations = await database.CountReservationsAsync(seatId);
        return new RoundResult(results, persistedReservations, wallClock.Elapsed);
    }

    private static async Task<AttemptResult> AttemptAsync(ISeatLockStrategy strategy, Guid seatId, Task startSignal)
    {
        await startSignal;
        long startedAt = Stopwatch.GetTimestamp();

        try
        {
            bool isReserved = await strategy.TryReserveSeatAsync(seatId, Guid.NewGuid());
            AttemptOutcome outcome = isReserved ? AttemptOutcome.Reserved : AttemptOutcome.Rejected;
            return new AttemptResult(outcome, Stopwatch.GetElapsedTime(startedAt), ErrorDescription: null);
        }
        catch (Exception exception)
        {
            return new AttemptResult(AttemptOutcome.Failed, Stopwatch.GetElapsedTime(startedAt), DescribeError(exception));
        }
    }

    private static string DescribeError(Exception exception)
    {
        return exception switch
        {
            PostgresException postgresException => $"PostgresException {postgresException.SqlState}",
            { InnerException: { } inner } => $"{exception.GetType().Name} ({inner.GetType().Name})",
            _ => exception.GetType().Name,
        };
    }
}