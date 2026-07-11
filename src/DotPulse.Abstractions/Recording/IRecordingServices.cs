using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;

namespace DotPulse.Abstractions.Recording;

/// <summary>Writes monitoring sessions to disk in JSON Lines format.</summary>
public interface ISessionRecorder : IAsyncDisposable
{
    Task StartAsync(ProcessDescriptor process, TimeSpan sampleInterval, string outputPath, CancellationToken cancellationToken);

    Task WriteSampleAsync(MetricSample sample, CancellationToken cancellationToken);

    Task WriteDiagnosticAsync(DiagnosticFinding finding, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}

/// <summary>Reads recorded sessions from disk.</summary>
public interface ISessionReader
{
    Task<RecordingMetadata> ReadMetadataAsync(string path, CancellationToken cancellationToken);

    IAsyncEnumerable<RecordingRecord> ReadRecordsAsync(string path, CancellationToken cancellationToken);
}

/// <summary>Replays a recorded session through the metric pipeline.</summary>
public interface ISessionReplayer
{
    IAsyncEnumerable<MetricSample> ReplayAsync(
        string path,
        double speed,
        TimeSpan? from,
        TimeSpan? to,
        CancellationToken cancellationToken);
}

/// <summary>Compares two recorded sessions.</summary>
public interface IRecordingComparer
{
    Task<RecordingComparison> CompareAsync(
        string baselinePath,
        string incidentPath,
        CancellationToken cancellationToken);
}
