namespace SeatLockSpike;

public sealed record StrategyReport(
    string StrategyName,
    int Rounds,
    int MinReservedPerRound,
    int MaxReservedPerRound,
    int MaxPersistedPerRound,
    int OverbookedRounds,
    int RoundsWithoutReservation,
    int RejectedCount,
    IReadOnlyDictionary<string, int> ErrorCounts,
    double P50Ms,
    double P95Ms,
    double P99Ms,
    double MaxMs,
    double MeanWallTimeMs)
{
    public int ErrorCount => ErrorCounts.Values.Sum();

    public static StrategyReport From(string strategyName, IReadOnlyList<RoundResult> rounds)
    {
        List<AttemptResult> attempts = rounds.SelectMany(round => round.Attempts).ToList();
        double[] sortedDurationsMs = attempts
            .Select(attempt => attempt.Duration.TotalMilliseconds)
            .Order()
            .ToArray();

        return new StrategyReport(
            strategyName,
            rounds.Count,
            MinReservedPerRound: rounds.Min(round => round.ReservedCount),
            MaxReservedPerRound: rounds.Max(round => round.ReservedCount),
            MaxPersistedPerRound: rounds.Max(round => round.PersistedReservations),
            OverbookedRounds: rounds.Count(round => round.ReservedCount > 1 || round.PersistedReservations > 1),
            RoundsWithoutReservation: rounds.Count(round => round.PersistedReservations == 0),
            RejectedCount: attempts.Count(attempt => attempt.Outcome == AttemptOutcome.Rejected),
            ErrorCounts: attempts
                .Where(attempt => attempt.Outcome == AttemptOutcome.Failed)
                .GroupBy(attempt => attempt.ErrorDescription!)
                .ToDictionary(group => group.Key, group => group.Count()),
            P50Ms: GetPercentile(sortedDurationsMs, 50),
            P95Ms: GetPercentile(sortedDurationsMs, 95),
            P99Ms: GetPercentile(sortedDurationsMs, 99),
            MaxMs: sortedDurationsMs[^1],
            MeanWallTimeMs: rounds.Average(round => round.WallTime.TotalMilliseconds));
    }

    private static double GetPercentile(double[] sortedValues, int percentile)
    {
        int nearestRankIndex = (int)Math.Ceiling(percentile / 100.0 * sortedValues.Length) - 1;
        return sortedValues[Math.Clamp(nearestRankIndex, 0, sortedValues.Length - 1)];
    }
}