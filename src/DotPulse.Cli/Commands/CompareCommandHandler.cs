using System.Text.Json;
using DotPulse.Abstractions;
using DotPulse.Abstractions.Recording;

namespace DotPulse.Cli.Commands;

public sealed class CompareCommandHandler(IRecordingComparer comparer)
{
    public async Task<int> ExecuteAsync(CompareOptions options, CancellationToken cancellationToken)
    {
        if (!File.Exists(options.BaselinePath))
        {
            Console.Error.WriteLine($"Baseline recording not found: {options.BaselinePath}");
            return ExitCodes.RecordingNotFound;
        }

        if (!File.Exists(options.IncidentPath))
        {
            Console.Error.WriteLine($"Incident recording not found: {options.IncidentPath}");
            return ExitCodes.RecordingNotFound;
        }

        var comparison = await comparer.CompareAsync(options.BaselinePath, options.IncidentPath, cancellationToken);

        if (options.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(comparison, new JsonSerializerOptions { WriteIndented = true }));
            return ExitCodes.Success;
        }

        PrintComparison(comparison);
        return ExitCodes.Success;
    }

    private static void PrintComparison(RecordingComparison comparison)
    {
        Console.WriteLine($"Comparing: {comparison.BaselineMetadata.Process.ProcessName} vs {comparison.IncidentMetadata.Process.ProcessName}");
        Console.WriteLine();
        Console.WriteLine("Ranking formula: regressions ranked by |percentage change| for metrics where higher values are worse.");
        Console.WriteLine();

        Console.WriteLine($"{"Metric",-30} {"Baseline Avg",12} {"Incident Avg",12} {"Diff",12} {"Change",10}");
        Console.WriteLine(new string('-', 80));

        foreach (var metric in comparison.Metrics.OrderByDescending(m => Math.Abs(m.PercentageDifference)))
        {
            var marker = metric.IsRegression ? " ⚠" : "";
            Console.WriteLine(
                $"{metric.Metric,-30} {metric.Baseline.Average,12:F2} {metric.Incident.Average,12:F2} {metric.AbsoluteDifference,12:F2} {metric.PercentageDifference,9:F1}%{marker}");
        }

        if (comparison.TopRegressions.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Top regressions:");
            foreach (var r in comparison.TopRegressions)
            {
                Console.WriteLine($"  {r.Metric}: {r.PercentageDifference:F1}% change (baseline {r.Baseline.Average:F2} → incident {r.Incident.Average:F2})");
            }
        }

        if (comparison.IncidentOnlyFindings.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Findings only in incident:");
            foreach (var f in comparison.IncidentOnlyFindings)
            {
                Console.WriteLine($"  [{f.Severity}] {f.Code}: {f.Summary}");
            }
        }

        if (comparison.SharedFindings.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Findings in both:");
            foreach (var f in comparison.SharedFindings)
            {
                Console.WriteLine($"  [{f.Severity}] {f.Code}: {f.Summary}");
            }
        }
    }
}

public sealed record CompareOptions(string BaselinePath, string IncidentPath, bool Json);
