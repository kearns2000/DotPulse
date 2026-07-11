namespace DotPulse.Abstractions.Metrics;

/// <summary>Latest values for all known metrics at a point in time.</summary>
public sealed record RuntimeSnapshot(
    DateTimeOffset Timestamp,
    IReadOnlyDictionary<MetricKind, double> Values);
