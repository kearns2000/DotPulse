namespace DotPulse.Abstractions.Processes;

/// <summary>Discovers and resolves running .NET processes.</summary>
public interface IProcessLocator
{
    Task<IReadOnlyList<ProcessDescriptor>> ListDotNetProcessesAsync(CancellationToken cancellationToken);

    Task<ProcessDescriptor?> GetByIdAsync(int processId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProcessDescriptor>> FindByNameAsync(string processName, CancellationToken cancellationToken);
}
