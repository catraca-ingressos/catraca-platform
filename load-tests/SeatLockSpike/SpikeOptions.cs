namespace SeatLockSpike;

public sealed record SpikeOptions(
    int RequestsPerRound,
    int Rounds,
    int WarmupRequests,
    int MaxPoolSize,
    IReadOnlyList<string> StrategyNames,
    string PostgresConnectionString,
    string RedisConnectionString,
    string? OutputPath)
{
    private const string DefaultPostgresConnectionString =
        "Host=localhost;Port=5432;Database=catraca;Username=catraca;Password=catraca_dev";

    private const string DefaultRedisConnectionString = "localhost:6379";

    public static SpikeOptions Parse(string[] args)
    {
        Dictionary<string, string> values = ReadKeyValuePairs(args);

        return new SpikeOptions(
            RequestsPerRound: ReadInt(values, "requests", 1000),
            Rounds: ReadInt(values, "rounds", 5),
            WarmupRequests: ReadInt(values, "warmup-requests", 100),
            MaxPoolSize: ReadInt(values, "max-pool-size", 50),
            StrategyNames: values.TryGetValue("strategies", out string? strategyList)
                ? strategyList.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [],
            PostgresConnectionString: values.GetValueOrDefault("postgres", DefaultPostgresConnectionString),
            RedisConnectionString: values.GetValueOrDefault("redis", DefaultRedisConnectionString),
            OutputPath: values.GetValueOrDefault("output"));
    }

    private static Dictionary<string, string> ReadKeyValuePairs(string[] args)
    {
        Dictionary<string, string> values = [];

        for (int index = 0; index < args.Length; index += 2)
        {
            string key = args[index];
            if (!key.StartsWith("--", StringComparison.Ordinal) || index + 1 >= args.Length)
            {
                throw new ArgumentException($"Expected '--name value', got '{key}'.");
            }

            values[key[2..]] = args[index + 1];
        }

        return values;
    }

    private static int ReadInt(Dictionary<string, string> values, string key, int defaultValue)
    {
        return values.TryGetValue(key, out string? value) ? int.Parse(value) : defaultValue;
    }
}