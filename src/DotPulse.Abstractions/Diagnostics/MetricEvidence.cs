using DotPulse.Abstractions.Metrics;

namespace DotPulse.Abstractions.Diagnostics;

/// <summary>Metric evidence supporting a diagnostic finding.</summary>
public sealed record MetricEvidence(
    MetricKind Metric,
    double CurrentValue,
    double? Threshold,
    string Description);
