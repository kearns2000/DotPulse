namespace DotPulse.Abstractions.Metrics;

/// <summary>Strongly typed runtime and process metric identifiers.</summary>
public enum MetricKind
{
    CpuUsage,
    WorkingSet,
    GcHeapSize,
    AllocationRate,
    Gen0Collections,
    Gen1Collections,
    Gen2Collections,
    ExceptionRate,
    ThreadPoolThreadCount,
    ThreadPoolQueueLength,
    ThreadPoolCompletedItems,
    TimerCount,
    LockContentionCount,
    GcTimePercent,
    ProcessUptimeSeconds
}
