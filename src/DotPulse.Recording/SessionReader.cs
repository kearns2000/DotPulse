using System.Text.Json;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;

namespace DotPulse.Recording;

/// <summary>Reads recorded sessions from JSON Lines files.</summary>
public sealed class SessionReader : ISessionReader
{
    public async Task<RecordingMetadata> ReadMetadataAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Recording file not found: {path}");
        }

        await using var stream = File.OpenRead(path);
        using var reader = new StreamReader(stream);
        var firstLine = await reader.ReadLineAsync(cancellationToken)
            ?? throw new InvalidOperationException("Recording file is empty.");

        using var doc = JsonDocument.Parse(firstLine);
        var root = doc.RootElement;

        if (!root.TryGetProperty("recordType", out var recordType) || recordType.GetString() != "metadata")
        {
            throw new InvalidOperationException("Recording file does not begin with a metadata record.");
        }

        var formatVersion = root.GetProperty("formatVersion").GetInt32();
        if (formatVersion > 1)
        {
            throw new InvalidOperationException($"Unsupported recording format version: {formatVersion}. Maximum supported version is 1.");
        }

        var createdAt = root.GetProperty("createdAt").GetDateTimeOffset();
        var processEl = root.GetProperty("process");
        var process = new ProcessDescriptor(
            processEl.GetProperty("processId").GetInt32(),
            processEl.GetProperty("processName").GetString() ?? "unknown",
            processEl.TryGetProperty("mainAssembly", out var ma) ? ma.GetString() : null,
            processEl.TryGetProperty("runtimeVersion", out var rv) ? rv.GetString() : null,
            null, null);

        var intervalMs = root.GetProperty("sampleIntervalMilliseconds").GetInt32();

        return new RecordingMetadata(formatVersion, createdAt, process, intervalMs);
    }

    public async IAsyncEnumerable<RecordingRecord> ReadRecordsAsync(
        string path,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Recording file not found: {path}");
        }

        await using var stream = File.OpenRead(path);
        using var reader = new StreamReader(stream);
        var isFirst = true;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                break;
            }
            if (isFirst)
            {
                isFirst = false;
                continue; // Skip metadata
            }

            RecordingRecord? record = null;
            try
            {
                record = ParseRecord(line);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Malformed record in recording: {ex.Message}", ex);
            }

            if (record is not null)
            {
                yield return record;
            }
        }
    }

    private static RecordingRecord? ParseRecord(string line)
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;
        var recordType = root.GetProperty("recordType").GetString();
        var timestamp = root.GetProperty("timestamp").GetDateTimeOffset();

        return recordType switch
        {
            "sample" => new SampleRecord(
                timestamp,
                Enum.Parse<MetricKind>(root.GetProperty("metric").GetString()!, true),
                root.GetProperty("value").GetDouble(),
                root.GetProperty("unit").GetString() ?? string.Empty),
            "diagnostic" => new DiagnosticRecord(
                timestamp,
                root.GetProperty("code").GetString() ?? string.Empty,
                Enum.Parse<DiagnosticSeverity>(root.GetProperty("severity").GetString()!, true),
                root.GetProperty("summary").GetString() ?? string.Empty),
            _ => null
        };
    }
}
