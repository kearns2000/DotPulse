using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Reports when a process appears idle with minimal activity.</summary>
public sealed class IdleProcessRule : IDiagnosticRule
{
    public string Code => "DOTPULSE007";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.IdleProcess;
        if (!config.Enabled)
        {
            return null;
        }

        var cpu = RuleHelpers.GetValue(context, MetricKind.CpuUsage);
        var allocRate = RuleHelpers.GetValue(context, MetricKind.AllocationRate);
        var queueLength = RuleHelpers.GetValue(context, MetricKind.ThreadPoolQueueLength);

        if (cpu > config.MaximumCpuPercent || allocRate > config.MaximumAllocationRate || queueLength > 0)
        {
            return null;
        }

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Information,
            "Process appears idle",
            $"CPU usage is {cpu:F2}%, allocation rate is {allocRate:F2} bytes/s, " +
            "and ThreadPool queue length is zero. The process has minimal activity.",
            [
                new MetricEvidence(MetricKind.CpuUsage, cpu, config.MaximumCpuPercent, "Low CPU usage"),
                new MetricEvidence(MetricKind.AllocationRate, allocRate, config.MaximumAllocationRate, "Minimal allocations"),
                new MetricEvidence(MetricKind.ThreadPoolQueueLength, queueLength, 0, "Empty ThreadPool queue")
            ],
            [
                new SuggestedAction("Generate load to observe behavior", null,
                    "Send requests to the process to observe runtime behavior under load.")
            ]);
    }
}
