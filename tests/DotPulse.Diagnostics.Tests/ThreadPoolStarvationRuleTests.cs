using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Diagnostics.Rules;
using FluentAssertions;

namespace DotPulse.Diagnostics.Tests;

public class ThreadPoolStarvationRuleTests
{
    private readonly ThreadPoolStarvationRule _rule = new();

    [Fact]
    public void Evaluate_TriggersWhenQueueElevatedAndCpuLow()
    {
        var interval = TimeSpan.FromSeconds(1);
        var queueValues = Enumerable.Repeat(150.0, 20).ToArray();
        var cpuValues = Enumerable.Repeat(30.0, 20).ToArray();
        var threadValues = Enumerable.Range(0, 20).Select(i => 10.0 + i).ToArray();
        var completedValues = Enumerable.Repeat(5.0, 20).ToArray();

        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.ThreadPoolQueueLength, queueValues, interval),
            (MetricKind.CpuUsage, cpuValues, interval),
            (MetricKind.ThreadPoolThreadCount, threadValues, interval),
            (MetricKind.ThreadPoolCompletedItems, completedValues, interval));

        var context = TestMetricWindowBuilder.CreateContext(window, trends);
        var finding = _rule.Evaluate(context);

        finding.Should().NotBeNull();
        finding!.Code.Should().Be("DOTPULSE001");
        finding.Severity.Should().Be(DiagnosticSeverity.Warning);
        finding.Evidence.Should().NotBeEmpty();
        finding.SuggestedActions.Should().HaveCountGreaterThan(0);
        finding.Explanation.Should().Contain("ThreadPool queue");
    }

    [Fact]
    public void Evaluate_DoesNotTriggerBelowThreshold()
    {
        var interval = TimeSpan.FromSeconds(1);
        var queueValues = Enumerable.Repeat(10.0, 20).ToArray();
        var cpuValues = Enumerable.Repeat(30.0, 20).ToArray();

        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.ThreadPoolQueueLength, queueValues, interval),
            (MetricKind.CpuUsage, cpuValues, interval));

        var context = TestMetricWindowBuilder.CreateContext(window, trends);
        _rule.Evaluate(context).Should().BeNull();
    }

    [Fact]
    public void Evaluate_DoesNotTriggerWhenDisabled()
    {
        var config = new DiagnosticConfiguration
        {
            ThreadPoolStarvation = new ThreadPoolStarvationConfig { Enabled = false }
        };

        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.ThreadPoolQueueLength, Enumerable.Repeat(200.0, 20).ToArray(), interval),
            (MetricKind.CpuUsage, Enumerable.Repeat(30.0, 20).ToArray(), interval));

        var context = TestMetricWindowBuilder.CreateContext(window, trends, config);
        _rule.Evaluate(context).Should().BeNull();
    }

    [Fact]
    public void Evaluate_DoesNotTriggerWhenMissingMetrics()
    {
        var (window, trends) = TestMetricWindowBuilder.Build(TimeSpan.FromMinutes(1));
        var context = TestMetricWindowBuilder.CreateContext(window, trends);
        _rule.Evaluate(context).Should().BeNull();
    }
}
