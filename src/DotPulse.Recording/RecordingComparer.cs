using DotPulse.Abstractions;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Recording;
using DotPulse.Diagnostics.Metrics;
using DotPulse.Diagnostics.Rules;

namespace DotPulse.Recording;

/// <summary>Compares two recorded sessions with transparent regression ranking.</summary>
public sealed class RecordingComparer(ISessionReader reader) : IRecordingComparer
{
    public async Task<RecordingComparison> CompareAsync(
        string baselinePath,
        string incidentPath,
        CancellationToken cancellationToken)
    {
        var baselineMeta = await reader.ReadMetadataAsync(baselinePath, cancellationToken);
        var incidentMeta = await reader.ReadMetadataAsync(incidentPath, cancellationToken);

        var baselineSamples = await LoadSamplesAsync(baselinePath, cancellationToken);
        var incidentSamples = await LoadSamplesAsync(incidentPath, cancellationToken);

        var baselineSummaries = ComputeSummaries(baselineSamples);
        var incidentSummaries = ComputeSummaries(incidentSamples);

        var allMetrics = baselineSummaries.Keys.Union(incidentSummaries.Keys).Distinct();
        var comparisons = new List<MetricComparison>();

        foreach (var metric in allMetrics)
        {
            var baseline = baselineSummaries.GetValueOrDefault(metric, EmptySummary(metric));
            var incident = incidentSummaries.GetValueOrDefault(metric, EmptySummary(metric));

            var absDiff = incident.Average - baseline.Average;
            var pctDiff = baseline.Average != 0 ? (absDiff / Math.Abs(baseline.Average)) * 100 : 0;
            var isRegression = MetricUnits.IsHigherWorse(metric)
                ? incident.Average > baseline.Average
                : incident.Average < baseline.Average;

            comparisons.Add(new MetricComparison(metric, baseline, incident, absDiff, pctDiff, isRegression));
        }

        var baselineFindings = EvaluateFindings(baselineSamples);
        var incidentFindings = EvaluateFindings(incidentSamples);

        var incidentOnly = incidentFindings
            .Where(i => baselineFindings.All(b => b.Code != i.Code))
            .ToList();

        var shared = incidentFindings
            .Where(i => baselineFindings.Any(b => b.Code == i.Code))
            .ToList();

        var topRegressions = comparisons
            .Where(c => c.IsRegression)
            .OrderByDescending(c => Math.Abs(c.PercentageDifference))
            .Take(10)
            .ToList();

        return new RecordingComparison(
            baselineMeta, incidentMeta, comparisons,
            baselineFindings, incidentFindings, incidentOnly, shared, topRegressions);
    }

    private static async Task<Dictionary<MetricKind, List<MetricSample>>> LoadSamplesAsync(
        string path, CancellationToken cancellationToken)
    {
        var samples = new Dictionary<MetricKind, List<MetricSample>>();
        var sessionReader = new SessionReader();

        await foreach (var record in sessionReader.ReadRecordsAsync(path, cancellationToken))
        {
            if (record is SampleRecord sample)
            {
                if (!samples.TryGetValue(sample.Metric, out var list))
                {
                    list = [];
                    samples[sample.Metric] = list;
                }

                list.Add(new MetricSample(sample.Timestamp, sample.Metric, sample.Value, sample.Unit));
            }
        }

        return samples;
    }

    private static Dictionary<MetricKind, MetricSummary> ComputeSummaries(
        Dictionary<MetricKind, List<MetricSample>> samplesByMetric)
    {
        var result = new Dictionary<MetricKind, MetricSummary>();
        foreach (var (metric, samples) in samplesByMetric)
        {
            if (samples.Count == 0)
            {
                continue;
            }

            var values = samples.Select(s => s.Value).OrderBy(v => v).ToArray();
            result[metric] = new MetricSummary(
                metric,
                values.Average(),
                values.Max(),
                values.Min(),
                TrendCalculator.Percentile(values, 50),
                TrendCalculator.Percentile(values, 95),
                TrendCalculator.Percentile(values, 99));
        }

        return result;
    }

    private static MetricSummary EmptySummary(MetricKind metric) =>
        new(metric, 0, 0, 0, 0, 0, 0);

    private static List<DiagnosticFinding> EvaluateFindings(Dictionary<MetricKind, List<MetricSample>> samplesByMetric)
    {
        var window = new RollingMetricWindow(TimeSpan.FromMinutes(5));
        foreach (var samples in samplesByMetric.Values.SelectMany(s => s))
        {
            window.Add(samples);
        }

        var trends = TrendCalculator.CalculateAll(window);
        var context = new DiagnosticContext(window, trends, DateTimeOffset.UtcNow, new DiagnosticConfiguration());
        var engine = new DiagnosticEngine([
            new ThreadPoolStarvationRule(),
            new AllocationPressureRule(),
            new MemoryRetentionRule(),
            new ExceptionStormRule(),
            new GcPressureRule(),
            new LockContentionRule(),
            new IdleProcessRule(),
            new ProcessMemoryGrowthRule()
        ]);

        return engine.Evaluate(context).ToList();
    }
}
