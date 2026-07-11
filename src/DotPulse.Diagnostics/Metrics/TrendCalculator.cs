using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Metrics;

/// <summary>Deterministic trend calculations for metric series.</summary>
public static class TrendCalculator
{
    public static MetricTrend Calculate(MetricSeries series)
    {
        var samples = series.Samples;
        if (samples.Count == 0)
        {
            return EmptyTrend(series.Metric);
        }

        var values = samples.Select(s => s.Value).ToArray();
        var current = values[^1];
        var previous = values.Length > 1 ? values[^2] : current;
        var min = values.Min();
        var max = values.Max();
        var avg = values.Average();
        var p50 = Percentile(values, 50);
        var p95 = Percentile(values, 95);
        var p99 = Percentile(values, 99);

        var ratePerSecond = CalculateRatePerSecond(samples);
        var percentageChange = previous != 0 ? ((current - previous) / Math.Abs(previous)) * 100 : 0;
        var slope = CalculateSlope(samples);
        var direction = DetermineDirection(slope, percentageChange);

        return new MetricTrend(
            series.Metric, current, previous, avg, min, max,
            ratePerSecond, percentageChange, slope, p50, p95, p99, direction);
    }

    public static IReadOnlyDictionary<MetricKind, MetricTrend> CalculateAll(IMetricWindow window)
    {
        var result = new Dictionary<MetricKind, MetricTrend>();
        foreach (var metric in window.GetAvailableMetrics())
        {
            result[metric] = Calculate(window.GetSeries(metric));
        }

        return result;
    }

    private static MetricTrend EmptyTrend(MetricKind metric) =>
        new(metric, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, TrendDirection.Stable);

    private static double CalculateRatePerSecond(IReadOnlyList<MetricSample> samples)
    {
        if (samples.Count < 2)
        {
            return 0;
        }

        var first = samples[0];
        var last = samples[^1];
        var elapsed = (last.Timestamp - first.Timestamp).TotalSeconds;
        if (elapsed <= 0)
        {
            return 0;
        }

        return (last.Value - first.Value) / elapsed;
    }

    private static double CalculateSlope(IReadOnlyList<MetricSample> samples)
    {
        if (samples.Count < 2)
        {
            return 0;
        }

        var n = samples.Count;
        var baseTime = samples[0].Timestamp.ToUnixTimeMilliseconds();
        double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;

        for (var i = 0; i < n; i++)
        {
            var x = samples[i].Timestamp.ToUnixTimeMilliseconds() - baseTime;
            var y = samples[i].Value;
            sumX += x;
            sumY += y;
            sumXY += x * y;
            sumX2 += x * x;
        }

        var denominator = n * sumX2 - sumX * sumX;
        if (Math.Abs(denominator) < double.Epsilon)
        {
            return 0;
        }

        return (n * sumXY - sumX * sumY) / denominator;
    }

    private static TrendDirection DetermineDirection(double slope, double percentageChange)
    {
        if (Math.Abs(slope) < 0.001 && Math.Abs(percentageChange) < 5)
        {
            return TrendDirection.Stable;
        }

        return slope > 0 || percentageChange > 5 ? TrendDirection.Rising : TrendDirection.Falling;
    }

    public static double Percentile(double[] sortedValues, double percentile)
    {
        if (sortedValues.Length == 0)
        {
            return 0;
        }

        Array.Sort(sortedValues);
        var index = (percentile / 100.0) * (sortedValues.Length - 1);
        var lower = (int)Math.Floor(index);
        var upper = (int)Math.Ceiling(index);
        if (lower == upper)
        {
            return sortedValues[lower];
        }

        var weight = index - lower;
        return sortedValues[lower] * (1 - weight) + sortedValues[upper] * weight;
    }
}
