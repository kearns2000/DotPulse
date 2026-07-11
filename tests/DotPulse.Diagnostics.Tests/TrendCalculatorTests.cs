using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Diagnostics.Metrics;
using DotPulse.Diagnostics.Rules;
using FluentAssertions;

namespace DotPulse.Diagnostics.Tests;

public class TrendCalculatorTests
{
    [Fact]
    public void Calculate_ReturnsCorrectStatistics()
    {
        var samples = new List<MetricSample>();
        var baseTime = DateTimeOffset.UtcNow;
        var values = new[] { 10.0, 20.0, 30.0, 40.0, 50.0 };
        for (var i = 0; i < values.Length; i++)
        {
            samples.Add(new MetricSample(baseTime.AddSeconds(i), MetricKind.CpuUsage, values[i], "%"));
        }

        var trend = TrendCalculator.Calculate(new MetricSeries(MetricKind.CpuUsage, samples));

        trend.Current.Should().Be(50);
        trend.Previous.Should().Be(40);
        trend.Minimum.Should().Be(10);
        trend.Maximum.Should().Be(50);
        trend.Average.Should().Be(30);
        trend.P50.Should().BeApproximately(30, 0.1);
        trend.Direction.Should().Be(TrendDirection.Rising);
    }

    [Fact]
    public void Calculate_EmptySeries_ReturnsZeros()
    {
        var trend = TrendCalculator.Calculate(new MetricSeries(MetricKind.CpuUsage, []));
        trend.Current.Should().Be(0);
        trend.Direction.Should().Be(TrendDirection.Stable);
    }

    [Fact]
    public void Percentile_IsDeterministic()
    {
        var values = new[] { 1.0, 2.0, 3.0, 4.0, 5.0, 6.0, 7.0, 8.0, 9.0, 10.0 };
        TrendCalculator.Percentile(values, 50).Should().BeApproximately(5.5, 0.1);
        TrendCalculator.Percentile(values, 95).Should().BeApproximately(9.55, 0.1);
        TrendCalculator.Percentile(values, 99).Should().BeApproximately(9.91, 0.1);
    }
}
