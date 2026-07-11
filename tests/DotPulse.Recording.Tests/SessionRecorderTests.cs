using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;
using DotPulse.Recording;
using FluentAssertions;

namespace DotPulse.Recording.Tests;

public class SessionRecorderTests
{
    [Fact]
    public async Task WriteAndRead_MetadataAndSamples()
    {
        var path = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid()}.dotpulse");
        try
        {
            var process = new ProcessDescriptor(1234, "TestApp", "TestApp.dll", ".NET 9", null, 100_000_000);
            var recorder = new SessionRecorder();
            await recorder.StartAsync(process, TimeSpan.FromSeconds(1), path, CancellationToken.None);

            var sample = new MetricSample(DateTimeOffset.UtcNow, MetricKind.CpuUsage, 75.0, "%");
            await recorder.WriteSampleAsync(sample, CancellationToken.None);
            await recorder.StopAsync(CancellationToken.None);

            var reader = new SessionReader();
            var metadata = await reader.ReadMetadataAsync(path, CancellationToken.None);

            metadata.FormatVersion.Should().Be(1);
            metadata.Process.ProcessId.Should().Be(1234);
            metadata.Process.ProcessName.Should().Be("TestApp");

            var records = new List<RecordingRecord>();
            await foreach (var record in reader.ReadRecordsAsync(path, CancellationToken.None))
            {
                records.Add(record);
            }

            records.Should().HaveCount(1);
            records[0].Should().BeOfType<SampleRecord>();
            ((SampleRecord)records[0]).Value.Should().Be(75.0);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task ReadMetadata_UnsupportedVersion_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid()}.dotpulse");
        try
        {
            await File.WriteAllTextAsync(path, """{"recordType":"metadata","formatVersion":99,"createdAt":"2026-01-01T00:00:00Z","process":{"processId":1,"processName":"x"},"sampleIntervalMilliseconds":1000}""");

            var reader = new SessionReader();
            var act = () => reader.ReadMetadataAsync(path, CancellationToken.None);
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*Unsupported*");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ReadRecords_MalformedRow_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid()}.dotpulse");
        try
        {
            await File.WriteAllTextAsync(path, """
                {"recordType":"metadata","formatVersion":1,"createdAt":"2026-01-01T00:00:00Z","process":{"processId":1,"processName":"x"},"sampleIntervalMilliseconds":1000}
                {not valid json}
                """);

            var reader = new SessionReader();
            var act = async () =>
            {
                await foreach (var _ in reader.ReadRecordsAsync(path, CancellationToken.None)) { }
            };

            await act.Should().ThrowAsync<InvalidOperationException>();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task LargeStreamedRecording_Works()
    {
        var path = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid()}.dotpulse");
        try
        {
            var process = new ProcessDescriptor(1, "Load", null, null, null, null);
            var recorder = new SessionRecorder();
            await recorder.StartAsync(process, TimeSpan.FromSeconds(1), path, CancellationToken.None);

            for (var i = 0; i < 1000; i++)
            {
                await recorder.WriteSampleAsync(
                    new MetricSample(DateTimeOffset.UtcNow.AddSeconds(i), MetricKind.CpuUsage, i % 100, "%"),
                    CancellationToken.None);
            }

            await recorder.StopAsync(CancellationToken.None);

            var count = 0;
            var reader = new SessionReader();
            await foreach (var record in reader.ReadRecordsAsync(path, CancellationToken.None))
            {
                count++;
            }

            count.Should().Be(1000);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
