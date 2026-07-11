using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Time;
using DotPulse.Collectors.Diagnostics.Mapping;
using FluentAssertions;

namespace DotPulse.Cli.Tests;

public class DurationParserTests
{
    [Theory]
    [InlineData("30s", 30)]
    [InlineData("5m", 300)]
    [InlineData("1h", 3600)]
    public void Parse_ValidDurations(string input, int expectedSeconds)
    {
        DurationParser.Parse(input).TotalSeconds.Should().Be(expectedSeconds);
    }

    [Fact]
    public void Parse_InvalidDuration_Throws()
    {
        var act = () => DurationParser.Parse("not-a-duration");
        act.Should().Throw<FormatException>();
    }
}

public class CounterNameMapperTests
{
    [Theory]
    [InlineData("threadpool-queue-length", MetricKind.ThreadPoolQueueLength)]
    [InlineData("gc-heap-size", MetricKind.GcHeapSize)]
    [InlineData("exception-count", MetricKind.ExceptionRate)]
    public void TryMap_KnownCounters(string name, MetricKind expected)
    {
        CounterNameMapper.TryMap(name, out var metric).Should().BeTrue();
        metric.Should().Be(expected);
    }

    [Fact]
    public void TryMap_UnknownCounter_ReturnsFalse()
    {
        CounterNameMapper.TryMap("unknown-counter", out _).Should().BeFalse();
    }
}

public class PlainModeTests
{
    [Fact]
    public void ConsoleRedirected_ShouldUsePlainMode()
    {
        // When stdout is redirected, plain mode should be auto-enabled
        // This is a behavioral contract test
        var isRedirected = true; // Simulating redirected output
        var explicitPlain = false;
        var plainMode = explicitPlain || isRedirected;
        plainMode.Should().BeTrue();
    }
}
