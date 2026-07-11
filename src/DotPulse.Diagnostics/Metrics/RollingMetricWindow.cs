using DotPulse.Abstractions.Metrics;

namespace DotPulse.Diagnostics.Metrics;

/// <summary>Rolling time window that evicts samples older than the configured duration.</summary>
public sealed class RollingMetricWindow(TimeSpan duration) : IMetricWindow
{
    private readonly object _lock = new();
    private readonly Dictionary<MetricKind, List<MetricSample>> _samples = new();
    private readonly Dictionary<MetricKind, double> _latestValues = new();

    public TimeSpan Duration { get; } = duration;

    public void Add(MetricSample sample)
    {
        lock (_lock)
        {
            if (!_samples.TryGetValue(sample.Metric, out var list))
            {
                list = [];
                _samples[sample.Metric] = list;
            }

            list.Add(sample);
            _latestValues[sample.Metric] = sample.Value;
            EvictOldSamples(sample.Timestamp);
        }
    }

    public MetricSeries GetSeries(MetricKind metric)
    {
        lock (_lock)
        {
            if (!_samples.TryGetValue(metric, out var list))
            {
                return new MetricSeries(metric, []);
            }

            return new MetricSeries(metric, list.ToList());
        }
    }

    public RuntimeSnapshot GetLatestSnapshot()
    {
        lock (_lock)
        {
            var timestamp = _samples.Values
                .SelectMany(s => s)
                .OrderByDescending(s => s.Timestamp)
                .Select(s => s.Timestamp)
                .FirstOrDefault(DateTimeOffset.UtcNow);

            return new RuntimeSnapshot(timestamp, new Dictionary<MetricKind, double>(_latestValues));
        }
    }

    public IReadOnlyList<MetricKind> GetAvailableMetrics()
    {
        lock (_lock)
        {
            return _samples.Keys.ToList();
        }
    }

    private void EvictOldSamples(DateTimeOffset referenceTime)
    {
        var cutoff = referenceTime - Duration;
        foreach (var (metric, list) in _samples)
        {
            list.RemoveAll(s => s.Timestamp < cutoff);
            if (list.Count == 0)
            {
                _latestValues.Remove(metric);
            }
        }
    }
}
