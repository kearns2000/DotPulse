using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;
using DotPulse.Recording;
using FluentAssertions;

namespace DotPulse.Recording.Tests;

public class RecordingComparerTests
{
    [Fact]
    public async Task Compare_EqualRecordings_ShowsNoRegressions()
    {
        var baseline = await CreateRecordingAsync("baseline", 50.0);
        var incident = await CreateRecordingAsync("incident", 50.0);

        try
        {
            var comparer = new RecordingComparer(new SessionReader());
            var result = await comparer.CompareAsync(baseline, incident, CancellationToken.None);

            result.Metrics.Should().NotBeEmpty();
            result.TopRegressions.Should().BeEmpty();
        }
        finally
        {
            File.Delete(baseline);
            File.Delete(incident);
        }
    }

    [Fact]
    public async Task Compare_RegressionDetected()
    {
        var baseline = await CreateRecordingAsync("baseline", 10.0);
        var incident = await CreateRecordingAsync("incident", 100.0);

        try
        {
            var comparer = new RecordingComparer(new SessionReader());
            var result = await comparer.CompareAsync(baseline, incident, CancellationToken.None);

            var cpuComparison = result.Metrics.First(m => m.Metric == MetricKind.CpuUsage);
            cpuComparison.IsRegression.Should().BeTrue();
            cpuComparison.PercentageDifference.Should().BeGreaterThan(0);
            result.TopRegressions.Should().NotBeEmpty();
        }
        finally
        {
            File.Delete(baseline);
            File.Delete(incident);
        }
    }

    [Fact]
    public async Task Compare_ZeroBaseline_HandlesGracefully()
    {
        var baseline = await CreateRecordingAsync("baseline", 0.0);
        var incident = await CreateRecordingAsync("incident", 50.0);

        try
        {
            var comparer = new RecordingComparer(new SessionReader());
            var result = await comparer.CompareAsync(baseline, incident, CancellationToken.None);
            result.Metrics.Should().NotBeEmpty();
        }
        finally
        {
            File.Delete(baseline);
            File.Delete(incident);
        }
    }

    private static async Task<string> CreateRecordingAsync(string name, double cpuValue)
    {
        var path = Path.Combine(Path.GetTempPath(), $"test-{name}-{Guid.NewGuid()}.dotpulse");
        var process = new ProcessDescriptor(1, name, null, null, null, null);
        var recorder = new SessionRecorder();
        await recorder.StartAsync(process, TimeSpan.FromSeconds(1), path, CancellationToken.None);

        for (var i = 0; i < 10; i++)
        {
            await recorder.WriteSampleAsync(
                new MetricSample(DateTimeOffset.UtcNow.AddSeconds(i), MetricKind.CpuUsage, cpuValue + i, "%"),
                CancellationToken.None);
            await recorder.WriteSampleAsync(
                new MetricSample(DateTimeOffset.UtcNow.AddSeconds(i), MetricKind.ExceptionRate, cpuValue, "/min"),
                CancellationToken.None);
        }

        await recorder.StopAsync(CancellationToken.None);
        return path;
    }
}
