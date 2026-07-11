namespace DotPulse.Abstractions.Metrics;

/// <summary>A single metric observation at a point in time.</summary>
public sealed record MetricSample(
    DateTimeOffset Timestamp,
    MetricKind Metric,
    double Value,
    string Unit);
