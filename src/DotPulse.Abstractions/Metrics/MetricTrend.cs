namespace DotPulse.Abstractions.Metrics;

/// <summary>Statistical summary and trend direction for a metric series.</summary>
public sealed record MetricTrend(
    MetricKind Metric,
    double Current,
    double Previous,
    double Average,
    double Minimum,
    double Maximum,
    double RatePerSecond,
    double PercentageChange,
    double Slope,
    double P50,
    double P95,
    double P99,
    TrendDirection Direction);

/// <summary>Direction of change for a metric trend.</summary>
public enum TrendDirection
{
    Stable,
    Rising,
    Falling
}
