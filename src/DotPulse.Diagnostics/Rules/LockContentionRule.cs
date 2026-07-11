using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects lock contention when contention rises while CPU is not saturated.</summary>
public sealed class LockContentionRule : IDiagnosticRule
{
    public string Code => "DOTPULSE006";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.LockContention;
        if (!config.Enabled || !RuleHelpers.HasMetric(context, MetricKind.LockContentionCount))
        {
            return null;
        }

        var contentionRate = RuleHelpers.GetValue(context, MetricKind.LockContentionCount);
        var cpu = RuleHelpers.GetValue(context, MetricKind.CpuUsage);
        var completedRate = RuleHelpers.GetValue(context, MetricKind.ThreadPoolCompletedItems);

        if (contentionRate < config.ContentionEventsPerMinute)
        {
            return null;
        }

        if (cpu >= config.MaximumCpuPercent)
        {
            return null;
        }

        var isRising = RuleHelpers.IsIncreasing(context.Window, MetricKind.LockContentionCount);

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Warning,
            "Lock contention detected",
            $"Monitor lock contention events at {contentionRate:F0}/min (threshold: {config.ContentionEventsPerMinute}/min) " +
            $"while CPU remains at {cpu:F1}% (below {config.MaximumCpuPercent}% saturation). " +
            $"Completed work rate is {completedRate:F0}/s. " +
            (isRising ? "Contention rate is increasing." : "Contention rate is elevated."),
            [
                new MetricEvidence(MetricKind.LockContentionCount, contentionRate, config.ContentionEventsPerMinute,
                    "Contention event rate exceeds threshold"),
                new MetricEvidence(MetricKind.CpuUsage, cpu, config.MaximumCpuPercent,
                    "CPU not saturated despite contention"),
                new MetricEvidence(MetricKind.ThreadPoolCompletedItems, completedRate, null,
                    "Completed work throughput")
            ],
            [
                new SuggestedAction("Profile lock contention", "dotnet-trace collect --providers Microsoft-DotNETCore-SampleProfiler",
                    "Capture a trace to identify contended locks."),
                new SuggestedAction("Review lock granularity", null,
                    "Consider finer-grained locking or lock-free alternatives."),
                new SuggestedAction("Check for lock ordering issues", null,
                    "Look for potential deadlocks from inconsistent lock acquisition order.")
            ]);
    }
}
