namespace DotPulse.Abstractions.Processes;

/// <summary>Describes a running .NET process available for monitoring.</summary>
public sealed record ProcessDescriptor(
    int ProcessId,
    string ProcessName,
    string? MainAssembly,
    string? RuntimeVersion,
    DateTimeOffset? StartTime,
    long? WorkingSetBytes);
