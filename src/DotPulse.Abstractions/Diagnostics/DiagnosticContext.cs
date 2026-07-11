using DotPulse.Abstractions.Metrics;

namespace DotPulse.Abstractions.Diagnostics;

/// <summary>Context passed to diagnostic rules for evaluation.</summary>
public sealed record DiagnosticContext(
    IMetricWindow Window,
    IReadOnlyDictionary<MetricKind, MetricTrend> Trends,
    DateTimeOffset EvaluationTime,
    DiagnosticConfiguration Configuration);
