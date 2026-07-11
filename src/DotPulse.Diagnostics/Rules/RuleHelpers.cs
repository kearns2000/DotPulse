using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Rules;

/// <summary>Base helpers for diagnostic rules.</summary>
internal static class RuleHelpers
{
    public static double GetValue(DiagnosticContext ctx, MetricKind metric, double defaultValue = 0)
    {
        return ctx.Trends.TryGetValue(metric, out var trend) ? trend.Current : defaultValue;
    }

    public static bool HasMetric(DiagnosticContext ctx, MetricKind metric) =>
        ctx.Trends.ContainsKey(metric);

    public static bool IsElevatedForDuration(IMetricWindow window, MetricKind metric, double threshold, int minimumSeconds)
    {
        var series = window.GetSeries(metric);
        if (series.Samples.Count == 0)
        {
            return false;
        }

        var elevatedSamples = series.Samples.Where(s => s.Value >= threshold).ToList();
        if (elevatedSamples.Count == 0)
        {
            return false;
        }

        var first = elevatedSamples[0].Timestamp;
        var last = elevatedSamples[^1].Timestamp;
        return (last - first).TotalSeconds >= minimumSeconds;
    }

    public static bool IsIncreasing(IMetricWindow window, MetricKind metric)
    {
        var series = window.GetSeries(metric);
        if (series.Samples.Count < 3)
        {
            return false;
        }

        var trend = Metrics.TrendCalculator.Calculate(series);
        return trend.Direction == TrendDirection.Rising;
    }
}
