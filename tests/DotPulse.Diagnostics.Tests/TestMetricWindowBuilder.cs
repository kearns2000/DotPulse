using DotPulse.Abstractions;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Diagnostics.Metrics;

namespace DotPulse.Diagnostics.Tests;

/// <summary>Builds synthetic metric windows for deterministic diagnostic tests.</summary>
public static class TestMetricWindowBuilder
{
    public static (RollingMetricWindow Window, Dictionary<MetricKind, MetricTrend> Trends) Build(
        TimeSpan windowDuration,
        params (MetricKind Metric, double[] Values, TimeSpan SampleInterval)[] series)
    {
        var window = new RollingMetricWindow(windowDuration);
        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-5);

        foreach (var (metric, values, interval) in series)
        {
            for (var i = 0; i < values.Length; i++)
            {
                window.Add(new MetricSample(
                    baseTime + TimeSpan.FromTicks(interval.Ticks * i),
                    metric,
                    values[i],
                    MetricUnits.GetDefaultUnit(metric)));
            }
        }

        var trends = TrendCalculator.CalculateAll(window);
        return (window, new Dictionary<MetricKind, MetricTrend>(trends));
    }

    public static DiagnosticContext CreateContext(
        RollingMetricWindow window,
        Dictionary<MetricKind, MetricTrend> trends,
        DiagnosticConfiguration? config = null) =>
        new(window, trends, DateTimeOffset.UtcNow, config ?? new DiagnosticConfiguration());
}
