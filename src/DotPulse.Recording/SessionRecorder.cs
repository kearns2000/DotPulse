using System.Text.Json;
using System.Text.Json.Serialization;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;

namespace DotPulse.Recording;

/// <summary>Writes monitoring sessions to disk in versioned JSON Lines format.</summary>
public sealed class SessionRecorder : ISessionRecorder
{
    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();
    private StreamWriter? _writer;
    private string? _path;

    public async Task StartAsync(ProcessDescriptor process, TimeSpan sampleInterval, string outputPath, CancellationToken cancellationToken)
    {
        _path = outputPath;
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var stream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
        _writer = new StreamWriter(stream) { AutoFlush = false };

        var metadata = new
        {
            recordType = "metadata",
            formatVersion = 1,
            createdAt = DateTimeOffset.UtcNow,
            process = new
            {
                processId = process.ProcessId,
                processName = process.ProcessName,
                mainAssembly = process.MainAssembly,
                runtimeVersion = process.RuntimeVersion
            },
            sampleIntervalMilliseconds = (int)sampleInterval.TotalMilliseconds
        };

        await WriteLineAsync(metadata, cancellationToken);
    }

    public async Task WriteSampleAsync(MetricSample sample, CancellationToken cancellationToken)
    {
        if (_writer is null)
        {
            throw new InvalidOperationException("Recorder has not been started.");
        }

        var record = new
        {
            recordType = "sample",
            timestamp = sample.Timestamp,
            metric = sample.Metric.ToString(),
            value = sample.Value,
            unit = sample.Unit
        };

        await WriteLineAsync(record, cancellationToken);
    }

    public async Task WriteDiagnosticAsync(DiagnosticFinding finding, CancellationToken cancellationToken)
    {
        if (_writer is null)
        {
            throw new InvalidOperationException("Recorder has not been started.");
        }

        var record = new
        {
            recordType = "diagnostic",
            timestamp = DateTimeOffset.UtcNow,
            code = finding.Code,
            severity = finding.Severity.ToString(),
            summary = finding.Summary
        };

        await WriteLineAsync(record, cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_writer is not null)
        {
            await _writer.FlushAsync(cancellationToken);
            await _writer.DisposeAsync();
            _writer = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_writer is not null)
        {
            await _writer.DisposeAsync();
            _writer = null;
        }
    }

    private async Task WriteLineAsync(object record, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(record, JsonOptions);
        await _writer!.WriteLineAsync(json.AsMemory(), cancellationToken);
        await _writer.FlushAsync(cancellationToken);
    }

    internal static JsonSerializerOptions CreateOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}
