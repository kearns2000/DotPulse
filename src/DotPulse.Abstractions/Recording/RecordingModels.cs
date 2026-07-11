using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;

namespace DotPulse.Abstractions.Recording;

/// <summary>Metadata header for a .dotpulse recording file.</summary>
public sealed record RecordingMetadata(
    int FormatVersion,
    DateTimeOffset CreatedAt,
    ProcessDescriptor Process,
    int SampleIntervalMilliseconds);

/// <summary>Base type for records in a .dotpulse file.</summary>
public abstract record RecordingRecord(DateTimeOffset Timestamp);

public sealed record SampleRecord(
    DateTimeOffset Timestamp,
    MetricKind Metric,
    double Value,
    string Unit) : RecordingRecord(Timestamp);

public sealed record DiagnosticRecord(
    DateTimeOffset Timestamp,
    string Code,
    DiagnosticSeverity Severity,
    string Summary) : RecordingRecord(Timestamp);

/// <summary>Statistical summary for a metric in a recording.</summary>
public sealed record MetricSummary(
    MetricKind Metric,
    double Average,
    double Peak,
    double Minimum,
    double P50,
    double P95,
    double P99);

/// <summary>Comparison of a single metric between baseline and incident.</summary>
public sealed record MetricComparison(
    MetricKind Metric,
    MetricSummary Baseline,
    MetricSummary Incident,
    double AbsoluteDifference,
    double PercentageDifference,
    bool IsRegression);

/// <summary>Full comparison result between two recordings.</summary>
public sealed record RecordingComparison(
    RecordingMetadata BaselineMetadata,
    RecordingMetadata IncidentMetadata,
    IReadOnlyList<MetricComparison> Metrics,
    IReadOnlyList<DiagnosticFinding> BaselineFindings,
    IReadOnlyList<DiagnosticFinding> IncidentFindings,
    IReadOnlyList<DiagnosticFinding> IncidentOnlyFindings,
    IReadOnlyList<DiagnosticFinding> SharedFindings,
    IReadOnlyList<MetricComparison> TopRegressions);
