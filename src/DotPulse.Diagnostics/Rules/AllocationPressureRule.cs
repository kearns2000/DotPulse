using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects high allocation pressure with frequent GC activity.</summary>
public sealed class AllocationPressureRule : IDiagnosticRule
{
    public string Code => "DOTPULSE002";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.AllocationPressure;
        if (!config.Enabled || !RuleHelpers.HasMetric(context, MetricKind.AllocationRate))
        {
            return null;
        }

        var allocRate = RuleHelpers.GetValue(context, MetricKind.AllocationRate);
        var allocRateMb = allocRate / (1024 * 1024);
        var gen0Rate = RuleHelpers.GetValue(context, MetricKind.Gen0Collections);
        var gen2Rate = RuleHelpers.GetValue(context, MetricKind.Gen2Collections);
        var cpu = RuleHelpers.GetValue(context, MetricKind.CpuUsage);

        if (allocRateMb < config.AllocationRateMegabytesPerSecond)
        {
            return null;
        }

        var gen0Elevated = gen0Rate >= config.Gen0CollectionsPerMinute;
        var gen2Rising = gen2Rate > 0 && RuleHelpers.IsIncreasing(context.Window, MetricKind.Gen2Collections);

        if (!gen0Elevated && !gen2Rising)
        {
            return null;
        }

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Warning,
            "High allocation pressure",
            $"Allocation rate is {allocRateMb:F1} MB/s (threshold: {config.AllocationRateMegabytesPerSecond} MB/s). " +
            $"Gen 0 collections at {gen0Rate:F0}/min and Gen 2 at {gen2Rate:F0}/min. " +
            $"CPU usage is {cpu:F1}%, indicating GC activity is consuming resources.",
            [
                new MetricEvidence(MetricKind.AllocationRate, allocRateMb, config.AllocationRateMegabytesPerSecond,
                    "Allocation rate exceeds threshold"),
                new MetricEvidence(MetricKind.Gen0Collections, gen0Rate, config.Gen0CollectionsPerMinute,
                    "Frequent Gen 0 collections"),
                new MetricEvidence(MetricKind.Gen2Collections, gen2Rate, null,
                    "Gen 2 collection activity"),
                new MetricEvidence(MetricKind.CpuUsage, cpu, null, "CPU usage alongside GC activity")
            ],
            [
                new SuggestedAction("Profile allocations", "dotnet-trace collect --providers Microsoft-DotNETCore-SampleProfiler",
                    "Capture an allocation profile to identify hot allocation sites."),
                new SuggestedAction("Review object lifetimes", null,
                    "Check for unnecessary object creation in hot paths."),
                new SuggestedAction("Consider object pooling", null,
                    "Use ArrayPool or ObjectPool for frequently allocated objects.")
            ]);
    }
}
