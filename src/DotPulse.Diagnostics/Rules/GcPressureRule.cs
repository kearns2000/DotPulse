using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects GC pressure from high collection rates and GC time.</summary>
public sealed class GcPressureRule : IDiagnosticRule
{
    public string Code => "DOTPULSE005";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.GcPressure;
        if (!config.Enabled)
        {
            return null;
        }

        var gen2Rate = RuleHelpers.GetValue(context, MetricKind.Gen2Collections);
        var gcTimePercent = RuleHelpers.GetValue(context, MetricKind.GcTimePercent);
        var allocRate = RuleHelpers.GetValue(context, MetricKind.AllocationRate);
        var cpu = RuleHelpers.GetValue(context, MetricKind.CpuUsage);

        var frequentGen2 = gen2Rate >= config.Gen2CollectionsPerMinute;
        var highGcTime = gcTimePercent >= config.GcTimePercentThreshold;
        var highAlloc = allocRate > 0;

        if (!frequentGen2 && !highGcTime)
        {
            return null;
        }

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Warning,
            "GC pressure detected",
            $"Gen 2 collections at {gen2Rate:F0}/min (threshold: {config.Gen2CollectionsPerMinute}/min). " +
            $"Time in GC: {gcTimePercent:F1}% (threshold: {config.GcTimePercentThreshold}%). " +
            $"Allocation rate is {allocRate / (1024 * 1024):F1} MB/s and CPU is {cpu:F1}%.",
            [
                new MetricEvidence(MetricKind.Gen2Collections, gen2Rate, config.Gen2CollectionsPerMinute,
                    "Frequent Gen 2 collections"),
                new MetricEvidence(MetricKind.GcTimePercent, gcTimePercent, config.GcTimePercentThreshold,
                    "High percentage of time in GC"),
                new MetricEvidence(MetricKind.AllocationRate, allocRate / (1024 * 1024), null,
                    "Sustained allocation rate"),
                new MetricEvidence(MetricKind.CpuUsage, cpu, null, "CPU usage with GC activity")
            ],
            [
                new SuggestedAction("Reduce allocation rate", null,
                    "Identify and reduce unnecessary allocations in hot paths."),
                new SuggestedAction("Review LOH allocations", null,
                    "Check for large object heap allocations that trigger Gen 2 collections."),
                new SuggestedAction("Profile GC", "dotnet-gcdump collect --process-id <pid>",
                    "Capture GC heap statistics for analysis.")
            ]);
    }
}
