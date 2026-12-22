using System.Globalization;
using System.Text;

namespace SeatLockSpike;

public static class ReportFormatter
{
    public static string Format(SpikeOptions options, string environmentDescription, IReadOnlyList<StrategyReport> reports)
    {
        StringBuilder markdown = new();
        markdown.AppendLine(CultureInfo.InvariantCulture, $"Data: {DateTime.Now:yyyy-MM-dd HH:mm}");
        markdown.AppendLine(CultureInfo.InvariantCulture, $"Ambiente: {environmentDescription}");
        markdown.AppendLine(CultureInfo.InvariantCulture,
            $"Carga: {options.RequestsPerRound} requisicoes simultaneas no mesmo assento, " +
            $"{options.Rounds} rodadas por estrategia (assento novo a cada rodada), " +
            $"aquecimento de {options.WarmupRequests} requisicoes descartado, pool de {options.MaxPoolSize} conexoes");
        markdown.AppendLine();
        markdown.AppendLine("| Estrategia | Reservas por rodada | Rodadas com overbooking | Recusadas (409) | Erros | p50 (ms) | p95 (ms) | p99 (ms) | max (ms) | Duracao media da rodada (ms) |");
        markdown.AppendLine("|---|---|---|---|---|---|---|---|---|---|");

        foreach (StrategyReport report in reports)
        {
            string reservedPerRound = report.MinReservedPerRound == report.MaxReservedPerRound
                ? report.MinReservedPerRound.ToString(CultureInfo.InvariantCulture)
                : $"{report.MinReservedPerRound} a {report.MaxReservedPerRound}";

            markdown.AppendLine(CultureInfo.InvariantCulture,
                $"| {report.StrategyName} | {reservedPerRound} | {report.OverbookedRounds} de {report.Rounds} " +
                $"| {report.RejectedCount} | {report.ErrorCount} | {report.P50Ms:F1} | {report.P95Ms:F1} " +
                $"| {report.P99Ms:F1} | {report.MaxMs:F1} | {report.MeanWallTimeMs:F0} |");
        }

        foreach (StrategyReport report in reports.Where(report => report.ErrorCount > 0))
        {
            markdown.AppendLine();
            markdown.AppendLine(CultureInfo.InvariantCulture, $"Erros de {report.StrategyName}:");
            foreach ((string errorDescription, int count) in report.ErrorCounts)
            {
                markdown.AppendLine(CultureInfo.InvariantCulture, $"- {errorDescription}: {count}");
            }
        }

        return markdown.ToString();
    }
}