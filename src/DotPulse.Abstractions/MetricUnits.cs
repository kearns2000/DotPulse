using DotPulse.Abstractions.Metrics;

namespace DotPulse.Abstractions;

/// <summary>Utility helpers for metric display and conversion.</summary>
public static class MetricUnits
{
    public static string GetDefaultUnit(MetricKind metric) => metric switch
    {
        MetricKind.CpuUsage => "%",
        MetricKind.WorkingSet => "bytes",
        MetricKind.GcHeapSize => "bytes",
        MetricKind.AllocationRate => "bytes/s",
        MetricKind.Gen0Collections => "/min",
        MetricKind.Gen1Collections => "/min",
        MetricKind.Gen2Collections => "/min",
        MetricKind.ExceptionRate => "/min",
        MetricKind.ThreadPoolThreadCount => "count",
        MetricKind.ThreadPoolQueueLength => "count",
        MetricKind.ThreadPoolCompletedItems => "/s",
        MetricKind.TimerCount => "count",
        MetricKind.LockContentionCount => "/min",
        MetricKind.GcTimePercent => "%",
        MetricKind.ProcessUptimeSeconds => "s",
        _ => string.Empty
    };

    public static bool IsHigherWorse(MetricKind metric) => metric switch
    {
        MetricKind.CpuUsage => true,
        MetricKind.WorkingSet => true,
        MetricKind.GcHeapSize => true,
        MetricKind.AllocationRate => true,
        MetricKind.Gen0Collections => true,
        MetricKind.Gen1Collections => true,
        MetricKind.Gen2Collections => true,
        MetricKind.ExceptionRate => true,
        MetricKind.ThreadPoolQueueLength => true,
        MetricKind.LockContentionCount => true,
        MetricKind.GcTimePercent => true,
        MetricKind.ThreadPoolThreadCount => false,
        MetricKind.ThreadPoolCompletedItems => false,
        MetricKind.TimerCount => false,
        MetricKind.ProcessUptimeSeconds => false,
        _ => false
    };
}
