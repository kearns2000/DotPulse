using DotPulse.Abstractions.Metrics;

namespace DotPulse.Abstractions.Collectors;

/// <summary>Collects runtime metrics from a .NET process via EventPipe or process APIs.</summary>
public interface IRuntimeMetricCollector : IAsyncDisposable
{
    IAsyncEnumerable<MetricSample> CollectAsync(
        int processId,
        TimeSpan interval,
        CancellationToken cancellationToken);
}
