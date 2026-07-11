using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Recording;

namespace DotPulse.Recording;

/// <summary>Replays recorded sessions with speed and time range controls.</summary>
public sealed class SessionReplayer(ISessionReader reader) : ISessionReplayer
{
    public async IAsyncEnumerable<MetricSample> ReplayAsync(
        string path,
        double speed,
        TimeSpan? from,
        TimeSpan? to,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var metadata = await reader.ReadMetadataAsync(path, cancellationToken);
        var startTime = metadata.CreatedAt;
        var endTime = to.HasValue ? startTime + to.Value : DateTimeOffset.MaxValue;
        var seekStart = from.HasValue ? startTime + from.Value : startTime;

        DateTimeOffset? firstSampleTime = null;
        DateTimeOffset replayStart = DateTimeOffset.UtcNow;
        MetricSample? previousSample = null;

        await foreach (var record in reader.ReadRecordsAsync(path, cancellationToken))
        {
            if (record is not SampleRecord sample)
            {
                continue;
            }

            if (sample.Timestamp < seekStart)
            {
                continue;
            }

            if (sample.Timestamp > endTime)
            {
                yield break;
            }

            firstSampleTime ??= sample.Timestamp;

            if (previousSample is not null && speed > 0)
            {
                var originalDelta = sample.Timestamp - previousSample.Timestamp;
                var replayDelta = TimeSpan.FromTicks((long)(originalDelta.Ticks / speed));
                try
                {
                    await Task.Delay(replayDelta, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    yield break;
                }
            }

            yield return new MetricSample(sample.Timestamp, sample.Metric, sample.Value, sample.Unit);
            previousSample = new MetricSample(sample.Timestamp, sample.Metric, sample.Value, sample.Unit);
        }
    }
}
