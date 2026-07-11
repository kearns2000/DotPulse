using DotPulse.Abstractions.Metrics;

namespace DotPulse.Collectors.Diagnostics.Mapping;

/// <summary>Maps EventPipe counter names to strongly typed MetricKind values.</summary>
public static class CounterNameMapper
{
    private static readonly Dictionary<string, MetricKind> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cpu-usage"] = MetricKind.CpuUsage,
        ["working-set"] = MetricKind.WorkingSet,
        ["gc-heap-size"] = MetricKind.GcHeapSize,
        ["alloc-rate"] = MetricKind.AllocationRate,
        ["gen-0-gc-count"] = MetricKind.Gen0Collections,
        ["gen-1-gc-count"] = MetricKind.Gen1Collections,
        ["gen-2-gc-count"] = MetricKind.Gen2Collections,
        ["exception-count"] = MetricKind.ExceptionRate,
        ["threadpool-thread-count"] = MetricKind.ThreadPoolThreadCount,
        ["threadpool-queue-length"] = MetricKind.ThreadPoolQueueLength,
        ["threadpool-completed-items-count"] = MetricKind.ThreadPoolCompletedItems,
        ["active-timer-count"] = MetricKind.TimerCount,
        ["monitor-lock-contention-count"] = MetricKind.LockContentionCount,
        ["time-in-gc"] = MetricKind.GcTimePercent,
        ["% time in gc since last gc"] = MetricKind.GcTimePercent,
    };

    public static bool TryMap(string counterName, out MetricKind metric) =>
        Map.TryGetValue(counterName, out metric);

    public static string GetUnit(MetricKind metric) => Abstractions.MetricUnits.GetDefaultUnit(metric);
}
