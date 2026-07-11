using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Diagnostics.Rules;
using FluentAssertions;

namespace DotPulse.Diagnostics.Tests;

public class ExceptionStormRuleTests
{
    private readonly ExceptionStormRule _rule = new();

    [Fact]
    public void Evaluate_TriggersWhenRateExceedsThreshold()
    {
        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.ExceptionRate, Enumerable.Repeat(150.0, 10).ToArray(), interval));

        var finding = _rule.Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));

        finding.Should().NotBeNull();
        finding!.Code.Should().Be("DOTPULSE004");
        finding.Severity.Should().Be(DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Evaluate_CriticalWhenRateVeryHigh()
    {
        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.ExceptionRate, Enumerable.Repeat(250.0, 10).ToArray(), interval));

        var finding = _rule.Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));
        finding!.Severity.Should().Be(DiagnosticSeverity.Critical);
    }

    [Fact]
    public void Evaluate_DoesNotTriggerBelowThreshold()
    {
        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.ExceptionRate, Enumerable.Repeat(5.0, 10).ToArray(), interval));

        _rule.Evaluate(TestMetricWindowBuilder.CreateContext(window, trends)).Should().BeNull();
    }
}

public class IdleProcessRuleTests
{
    [Fact]
    public void Evaluate_TriggersForIdleProcess()
    {
        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.CpuUsage, Enumerable.Repeat(0.1, 10).ToArray(), interval),
            (MetricKind.AllocationRate, Enumerable.Repeat(0.0, 10).ToArray(), interval),
            (MetricKind.ThreadPoolQueueLength, Enumerable.Repeat(0.0, 10).ToArray(), interval));

        var finding = new IdleProcessRule().Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));

        finding.Should().NotBeNull();
        finding!.Severity.Should().Be(DiagnosticSeverity.Information);
    }
}

public class AllocationPressureRuleTests
{
    [Fact]
    public void Evaluate_TriggersOnHighAllocationWithGen0()
    {
        var interval = TimeSpan.FromSeconds(1);
        var allocMbPerSec = 60.0 * 1024 * 1024;
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.AllocationRate, Enumerable.Repeat(allocMbPerSec, 10).ToArray(), interval),
            (MetricKind.Gen0Collections, Enumerable.Repeat(80.0, 10).ToArray(), interval),
            (MetricKind.Gen2Collections, Enumerable.Repeat(2.0, 10).ToArray(), interval),
            (MetricKind.CpuUsage, Enumerable.Repeat(60.0, 10).ToArray(), interval));

        var finding = new AllocationPressureRule().Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));
        finding.Should().NotBeNull();
        finding!.Code.Should().Be("DOTPULSE002");
    }
}

public class MemoryRetentionRuleTests
{
    [Fact]
    public void Evaluate_TriggersOnHeapGrowth()
    {
        var interval = TimeSpan.FromSeconds(2);
        var heapValues = Enumerable.Range(0, 20).Select(i => (100.0 + i * 10) * 1024 * 1024).ToArray();
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(2),
            (MetricKind.GcHeapSize, heapValues, interval),
            (MetricKind.Gen2Collections, Enumerable.Repeat(3.0, 20).ToArray(), interval));

        var finding = new MemoryRetentionRule().Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));
        finding.Should().NotBeNull();
        finding!.Summary.Should().Contain("retention");
    }
}

public class GcPressureRuleTests
{
    [Fact]
    public void Evaluate_TriggersOnFrequentGen2()
    {
        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.Gen2Collections, Enumerable.Repeat(10.0, 10).ToArray(), interval),
            (MetricKind.GcTimePercent, Enumerable.Repeat(15.0, 10).ToArray(), interval),
            (MetricKind.AllocationRate, Enumerable.Repeat(50.0 * 1024 * 1024, 10).ToArray(), interval));

        var finding = new GcPressureRule().Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));
        finding.Should().NotBeNull();
        finding!.Code.Should().Be("DOTPULSE005");
    }
}

public class LockContentionRuleTests
{
    [Fact]
    public void Evaluate_TriggersOnHighContention()
    {
        var interval = TimeSpan.FromSeconds(1);
        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(1),
            (MetricKind.LockContentionCount, Enumerable.Repeat(100.0, 15).ToArray(), interval),
            (MetricKind.CpuUsage, Enumerable.Repeat(40.0, 15).ToArray(), interval),
            (MetricKind.ThreadPoolCompletedItems, Enumerable.Repeat(10.0, 15).ToArray(), interval));

        var finding = new LockContentionRule().Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));
        finding.Should().NotBeNull();
        finding!.Code.Should().Be("DOTPULSE006");
    }
}

public class ProcessMemoryGrowthRuleTests
{
    [Fact]
    public void Evaluate_TriggersOnWorkingSetGrowth()
    {
        var interval = TimeSpan.FromSeconds(2);
        var wsValues = Enumerable.Range(0, 30).Select(i => (200.0 + i * 5) * 1024 * 1024).ToArray();
        var heapValues = Enumerable.Range(0, 30).Select(i => (100.0 + i * 3) * 1024 * 1024).ToArray();

        var (window, trends) = TestMetricWindowBuilder.Build(
            TimeSpan.FromMinutes(2),
            (MetricKind.WorkingSet, wsValues, interval),
            (MetricKind.GcHeapSize, heapValues, interval));

        var finding = new ProcessMemoryGrowthRule().Evaluate(TestMetricWindowBuilder.CreateContext(window, trends));
        finding.Should().NotBeNull();
        finding!.Code.Should().Be("DOTPULSE008");
    }
}
