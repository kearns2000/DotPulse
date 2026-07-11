namespace DotPulse.Abstractions.Metrics;

/// <summary>Time-ordered samples for a single metric within a window.</summary>
public sealed record MetricSeries(
    MetricKind Metric,
    IReadOnlyList<MetricSample> Samples);
