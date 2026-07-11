using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects ThreadPool starvation when queue grows while CPU has capacity.</summary>
public sealed class ThreadPoolStarvationRule : IDiagnosticRule
{
    public string Code => "DOTPULSE001";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.ThreadPoolStarvation;
        if (!config.Enabled || !RuleHelpers.HasMetric(context, MetricKind.ThreadPoolQueueLength))
        {
            return null;
        }

        var queueLength = RuleHelpers.GetValue(context, MetricKind.ThreadPoolQueueLength);
        var cpu = RuleHelpers.GetValue(context, MetricKind.CpuUsage);
        var threadCount = RuleHelpers.GetValue(context, MetricKind.ThreadPoolThreadCount);
        var completedRate = RuleHelpers.GetValue(context, MetricKind.ThreadPoolCompletedItems);

        if (queueLength < config.QueueLengthThreshold)
        {
            return null;
        }

        if (!RuleHelpers.IsElevatedForDuration(context.Window, MetricKind.ThreadPoolQueueLength,
                config.QueueLengthThreshold, config.MinimumDurationSeconds))
        {
            return null;
        }

        if (cpu >= config.MaximumCpuPercent)
        {
            return null;
        }

        var isQueueRising = RuleHelpers.IsIncreasing(context.Window, MetricKind.ThreadPoolQueueLength);

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Warning,
            "Probable ThreadPool starvation",
            $"The ThreadPool queue has remained elevated (current: {queueLength:F0}) for at least {config.MinimumDurationSeconds} seconds " +
            $"while CPU usage remains below {config.MaximumCpuPercent}% (current: {cpu:F1}%). " +
            $"Worker thread count is {threadCount:F0} and completed work rate is {completedRate:F0}/s, " +
            "but completed work is not keeping pace with queued work.",
            [
                new MetricEvidence(MetricKind.ThreadPoolQueueLength, queueLength, config.QueueLengthThreshold,
                    "Queue length elevated above threshold"),
                new MetricEvidence(MetricKind.CpuUsage, cpu, config.MaximumCpuPercent,
                    "CPU below saturation threshold"),
                new MetricEvidence(MetricKind.ThreadPoolThreadCount, threadCount, null,
                    "Active worker thread count"),
                new MetricEvidence(MetricKind.ThreadPoolCompletedItems, completedRate, null,
                    "Completed work items per second")
            ],
            [
                new SuggestedAction("Capture a short trace", "dotnet-trace collect --process-id <pid> --duration 00:00:30",
                    "Collect a 30-second trace to identify blocking calls."),
                new SuggestedAction("Inspect blocking synchronous calls", null,
                    "Look for synchronous I/O or long-running operations on ThreadPool threads."),
                new SuggestedAction("Inspect sync-over-async usage", null,
                    "Check for .Result, .Wait(), or .GetAwaiter().GetResult() on async operations."),
                new SuggestedAction("Check connection pool exhaustion", null,
                    "Verify database and HTTP connection pools are not exhausted.")
            ]);
    }
}
