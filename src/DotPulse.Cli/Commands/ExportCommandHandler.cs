using System.Globalization;
using System.Text;
using DotPulse.Abstractions;
using DotPulse.Abstractions.Recording;

namespace DotPulse.Cli.Commands;

public sealed class ExportCommandHandler(ISessionReader sessionReader)
{
    public async Task<int> ExecuteAsync(ExportOptions options, CancellationToken cancellationToken)
    {
        if (!File.Exists(options.RecordingPath))
        {
            Console.Error.WriteLine($"Recording file not found: {options.RecordingPath}");
            return ExitCodes.RecordingNotFound;
        }

        var metadata = await sessionReader.ReadMetadataAsync(options.RecordingPath, cancellationToken);
        var samples = new List<SampleRecord>();

        await foreach (var record in sessionReader.ReadRecordsAsync(options.RecordingPath, cancellationToken))
        {
            if (record is SampleRecord sample)
            {
                samples.Add(sample);
            }
        }

        var output = options.Format.ToLowerInvariant() switch
        {
            "json" => ExportJson(metadata, samples),
            "csv" => ExportCsv(samples),
            "markdown" => ExportMarkdown(metadata, samples),
            _ => throw new ArgumentException($"Unsupported format: {options.Format}")
        };

        Console.WriteLine(output);
        return ExitCodes.Success;
    }

    private static string ExportJson(RecordingMetadata metadata, List<SampleRecord> samples)
    {
        var obj = new { metadata, samples };
        return System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }

    private static string ExportCsv(List<SampleRecord> samples)
    {
        var sb = new StringBuilder();
        sb.AppendLine("timestamp,metric,value,unit");
        foreach (var s in samples)
        {
            sb.AppendLine($"{s.Timestamp:O},{s.Metric},{s.Value.ToString(CultureInfo.InvariantCulture)},{s.Unit}");
        }

        return sb.ToString();
    }

    private static string ExportMarkdown(RecordingMetadata metadata, List<SampleRecord> samples)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# DotPulse Recording Export");
        sb.AppendLine();
        sb.AppendLine($"**Process:** {metadata.Process.ProcessName} (PID {metadata.Process.ProcessId})");
        sb.AppendLine($"**Created:** {metadata.CreatedAt:O}");
        sb.AppendLine($"**Samples:** {samples.Count}");
        sb.AppendLine();
        sb.AppendLine("| Timestamp | Metric | Value | Unit |");
        sb.AppendLine("|-----------|--------|-------|------|");

        foreach (var s in samples.Take(100))
        {
            sb.AppendLine($"| {s.Timestamp:O} | {s.Metric} | {s.Value:F2} | {s.Unit} |");
        }

        if (samples.Count > 100)
        {
            sb.AppendLine($"| ... | ({samples.Count - 100} more rows) | | |");
        }

        return sb.ToString();
    }
}

public sealed record ExportOptions(string RecordingPath, string Format);
