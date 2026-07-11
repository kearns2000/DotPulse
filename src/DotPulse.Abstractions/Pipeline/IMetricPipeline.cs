using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;

namespace DotPulse.Abstractions.Pipeline;

/// <summary>Aggregated dashboard state for rendering.</summary>
public sealed record DashboardState(
    ProcessDescriptor Process,
    RuntimeSnapshot Snapshot,
    IReadOnlyDictionary<MetricKind, MetricTrend> Trends,
    IReadOnlyList<DiagnosticFinding> Findings,
    bool IsPaused,
    bool IsRecording,
    bool DiagnosticsEnabled,
    DashboardView ActiveView);

/// <summary>Dashboard view selection.</summary>
public enum DashboardView
{
    Overview,
    GcDetails,
    ThreadPoolDetails,
    Diagnostics
}

/// <summary>Coordinates metric collection, windowing, diagnostics, and recording.</summary>
public interface IMetricPipeline : IAsyncDisposable
{
    DashboardState CurrentState { get; }

    event Action<DashboardState>? StateUpdated;

    Task RunAsync(
        ProcessDescriptor process,
        TimeSpan refreshInterval,
        TimeSpan windowDuration,
        bool diagnosticsEnabled,
        string? recordingPath,
        DiagnosticConfiguration? configOverride,
        CancellationToken cancellationToken);

    Task RunReplayAsync(
        IAsyncEnumerable<MetricSample> samples,
        ProcessDescriptor process,
        TimeSpan refreshInterval,
        TimeSpan windowDuration,
        bool diagnosticsEnabled,
        CancellationToken cancellationToken);

    void TogglePause();
    void ToggleRecording(string outputPath);
    void ToggleDiagnostics();
    void SetView(DashboardView view);
}
