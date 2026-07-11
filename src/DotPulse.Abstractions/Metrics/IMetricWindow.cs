namespace DotPulse.Abstractions.Metrics;

/// <summary>Rolling time window of metric samples with eviction of stale data.</summary>
public interface IMetricWindow
{
    TimeSpan Duration { get; }

    void Add(MetricSample sample);

    MetricSeries GetSeries(MetricKind metric);

    RuntimeSnapshot GetLatestSnapshot();

    IReadOnlyList<MetricKind> GetAvailableMetrics();
}
