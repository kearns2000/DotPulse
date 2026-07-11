namespace DotPulse.Abstractions.Diagnostics;

/// <summary>Configurable thresholds for diagnostic rules.</summary>
public sealed record DiagnosticConfiguration
{
    public ThreadPoolStarvationConfig ThreadPoolStarvation { get; init; } = new();
    public ExceptionStormConfig ExceptionStorm { get; init; } = new();
    public MemoryGrowthConfig MemoryGrowth { get; init; } = new();
    public AllocationPressureConfig AllocationPressure { get; init; } = new();
    public MemoryRetentionConfig MemoryRetention { get; init; } = new();
    public GcPressureConfig GcPressure { get; init; } = new();
    public LockContentionConfig LockContention { get; init; } = new();
    public IdleProcessConfig IdleProcess { get; init; } = new();
}

public sealed record ThreadPoolStarvationConfig
{
    public bool Enabled { get; init; } = true;
    public double QueueLengthThreshold { get; init; } = 100;
    public int MinimumDurationSeconds { get; init; } = 15;
    public double MaximumCpuPercent { get; init; } = 75;
}

public sealed record ExceptionStormConfig
{
    public bool Enabled { get; init; } = true;
    public double ExceptionsPerMinute { get; init; } = 100;
    public double PercentageIncreaseThreshold { get; init; } = 200;
}

public sealed record MemoryGrowthConfig
{
    public bool Enabled { get; init; } = true;
    public double MegabytesPerMinute { get; init; } = 100;
}

public sealed record AllocationPressureConfig
{
    public bool Enabled { get; init; } = true;
    public double AllocationRateMegabytesPerSecond { get; init; } = 50;
    public double Gen0CollectionsPerMinute { get; init; } = 60;
}

public sealed record MemoryRetentionConfig
{
    public bool Enabled { get; init; } = true;
    public double HeapGrowthMegabytes { get; init; } = 50;
    public int MinimumObservationSeconds { get; init; } = 30;
}

public sealed record GcPressureConfig
{
    public bool Enabled { get; init; } = true;
    public double GcTimePercentThreshold { get; init; } = 10;
    public double Gen2CollectionsPerMinute { get; init; } = 5;
}

public sealed record LockContentionConfig
{
    public bool Enabled { get; init; } = true;
    public double ContentionEventsPerMinute { get; init; } = 50;
    public double MaximumCpuPercent { get; init; } = 80;
}

public sealed record IdleProcessConfig
{
    public bool Enabled { get; init; } = true;
    public double MaximumCpuPercent { get; init; } = 1;
    public double MaximumAllocationRate { get; init; } = 0.1;
}
