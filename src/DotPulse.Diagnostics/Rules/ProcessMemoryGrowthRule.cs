using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects process memory growth in working set alongside heap growth.</summary>
public sealed class ProcessMemoryGrowthRule : IDiagnosticRule
{
    public string Code => "DOTPULSE008";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.MemoryGrowth;
        if (!config.Enabled || !RuleHelpers.HasMetric(context, MetricKind.WorkingSet))
        {
            return null;
        }

        var workingSetSeries = context.Window.GetSeries(MetricKind.WorkingSet);
        if (workingSetSeries.Samples.Count < 3)
        {
            return null;
        }

        var trend = context.Trends[MetricKind.WorkingSet];
        var growthMbPerMin = trend.RatePerSecond * 60 / (1024 * 1024);
        var heapTrend = RuleHelpers.HasMetric(context, MetricKind.GcHeapSize)
            ? context.Trends.GetValueOrDefault(MetricKind.GcHeapSize)
            : null;

        if (Math.Abs(growthMbPerMin) < config.MegabytesPerMinute || growthMbPerMin <= 0)
        {
            return null;
        }

        var heapAlsoRising = heapTrend?.Direction == TrendDirection.Rising;

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Warning,
            "Process memory growth",
            $"Working set is growing at {growthMbPerMin:F1} MB/min (threshold: {config.MegabytesPerMinute} MB/min). " +
            (heapAlsoRising
                ? "GC heap size is also rising, suggesting managed memory growth."
                : "Working set growth may include native or mapped memory."),
            [
                new MetricEvidence(MetricKind.WorkingSet, trend.Current / (1024 * 1024), config.MegabytesPerMinute,
                    "Working set growth rate"),
                new MetricEvidence(MetricKind.GcHeapSize,
                    RuleHelpers.GetValue(context, MetricKind.GcHeapSize) / (1024 * 1024), null,
                    "GC heap size")
            ],
            [
                new SuggestedAction("Monitor over a longer window", null,
                    "Continue monitoring to confirm sustained growth vs transient spike."),
                new SuggestedAction("Compare with baseline", "dotpulse compare baseline.dotpulse current.dotpulse",
                    "Compare memory growth against a known-good session."),
                new SuggestedAction("Capture memory dump", "dotnet-dump collect --process-id <pid>",
                    "Capture a dump if growth continues.")
            ]);
    }
}
