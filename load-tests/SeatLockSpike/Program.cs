using System.Runtime.InteropServices;

using Npgsql;

using SeatLockSpike;
using SeatLockSpike.Strategies;

using StackExchange.Redis;

SpikeOptions options = SpikeOptions.Parse(args);

NpgsqlConnectionStringBuilder connectionStringBuilder = new(options.PostgresConnectionString)
{
    MaxPoolSize = options.MaxPoolSize,
};
await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionStringBuilder);
await using ConnectionMultiplexer redisConnection = await ConnectionMultiplexer.ConnectAsync(options.RedisConnectionString);

SpikeDatabase database = new(dataSource);
await database.CreateSchemaAsync();

ConditionalUpdateStrategy conditionalUpdate = new(dataSource);
ISeatLockStrategy[] allStrategies =
[
    new NoLockStrategy(dataSource),
    conditionalUpdate,
    new SelectForUpdateStrategy(dataSource),
    new RedisLockStrategy(redisConnection.GetDatabase(), conditionalUpdate),
];

ISeatLockStrategy[] selectedStrategies = options.StrategyNames.Count == 0
    ? allStrategies
    : allStrategies.Where(strategy => options.StrategyNames.Contains(strategy.Name)).ToArray();

RoundRunner runner = new(database);
List<StrategyReport> reports = [];

foreach (ISeatLockStrategy strategy in selectedStrategies)
{
    Console.Error.WriteLine($"Running {strategy.Name}...");
    await runner.RunAsync(strategy, options.WarmupRequests);

    List<RoundResult> rounds = [];
    for (int round = 0; round < options.Rounds; round++)
    {
        rounds.Add(await runner.RunAsync(strategy, options.RequestsPerRound));
    }

    reports.Add(StrategyReport.From(strategy.Name, rounds));
}

string redisVersion = redisConnection.GetServers()[0].Version.ToString();
string environmentDescription =
    $"{RuntimeInformation.OSDescription}, {Environment.ProcessorCount} CPUs, {RuntimeInformation.FrameworkDescription}, " +
    $"PostgreSQL {await database.GetServerVersionAsync()} e Redis {redisVersion} no Docker local";

string report = ReportFormatter.Format(options, environmentDescription, reports);
Console.WriteLine(report);

if (options.OutputPath is not null)
{
    await File.WriteAllTextAsync(options.OutputPath, report);
}

await database.DropSchemaAsync();