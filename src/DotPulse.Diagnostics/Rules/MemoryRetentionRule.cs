using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Detects possible memory retention when heap grows without returning to baseline.</summary>
public sealed class MemoryRetentionRule : IDiagnosticRule
{
    public string Code => "DOTPULSE003";

    public DiagnosticFinding? Evaluate(DiagnosticContext context)
    {
        var config = context.Configuration.MemoryRetention;
        if (!config.Enabled || !RuleHelpers.HasMetric(context, MetricKind.GcHeapSize))
        {
            return null;
        }

        var series = context.Window.GetSeries(MetricKind.GcHeapSize);
        if (series.Samples.Count < 3)
        {
            return null;
        }

        var elapsed = (series.Samples[^1].Timestamp - series.Samples[0].Timestamp).TotalSeconds;
        if (elapsed < config.MinimumObservationSeconds)
        {
            return null;
        }

        var heapMb = RuleHelpers.GetValue(context, MetricKind.GcHeapSize) / (1024 * 1024);
        var minHeapMb = series.Samples.Min(s => s.Value) / (1024 * 1024);
        var growthMb = heapMb - minHeapMb;
        var gen2Rate = RuleHelpers.GetValue(context, MetricKind.Gen2Collections);
        var isRising = RuleHelpers.IsIncreasing(context.Window, MetricKind.GcHeapSize);

        if (growthMb < config.HeapGrowthMegabytes || !isRising)
        {
            return null;
        }

        if (gen2Rate <= 0)
        {
            return null;
        }

        return new DiagnosticFinding(
            Code,
            DiagnosticSeverity.Warning,
            "Possible memory retention",
            $"GC heap has grown by {growthMb:F0} MB from its recent minimum of {minHeapMb:F0} MB " +
            $"over {elapsed:F0} seconds. Gen 2 collections occurred at {gen2Rate:F0}/min " +
            "but the heap did not materially return toward its prior baseline. " +
            "This pattern suggests possible object retention requiring investigation.",
            [
                new MetricEvidence(MetricKind.GcHeapSize, heapMb, config.HeapGrowthMegabytes,
                    "Heap size growth from recent minimum"),
                new MetricEvidence(MetricKind.Gen2Collections, gen2Rate, null,
                    "Gen 2 collections occurred without heap recovery")
            ],
            [
                new SuggestedAction("Capture a heap dump", "dotnet-dump collect --process-id <pid>",
                    "Take a heap dump to identify retained object graphs."),
                new SuggestedAction("Review static caches and singletons", null,
                    "Check for unbounded collections or event handler leaks."),
                new SuggestedAction("Compare with a healthy baseline recording", "dotpulse compare baseline.dotpulse current.dotpulse",
                    "Compare heap growth against a known-good session.")
            ]);
    }
}
