using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Pipeline;
using Spectre.Console;

namespace DotPulse.Terminal;

/// <summary>Interactive process picker for selecting a .NET process to monitor.</summary>
public static class ProcessPicker
{
    public static async Task<ProcessDescriptor?> SelectAsync(
        IProcessLocator locator,
        string? nameFilter,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ProcessDescriptor> processes;
        if (!string.IsNullOrWhiteSpace(nameFilter))
        {
            processes = await locator.FindByNameAsync(nameFilter, cancellationToken);
            if (processes.Count == 1)
            {
                return processes[0];
            }
        }
        else
        {
            processes = await locator.ListDotNetProcessesAsync(cancellationToken);
        }

        if (processes.Count == 0)
        {
            return null;
        }

        if (Console.IsOutputRedirected)
        {
            return processes[0];
        }

        var selection = AnsiConsole.Prompt(
            new SelectionPrompt<ProcessDescriptor>()
                .Title("[bold]Select a .NET process[/]")
                .PageSize(15)
                .AddChoices(processes)
                .UseConverter(p =>
                    $"{p.ProcessId,6}  {p.ProcessName,-24}  {(p.WorkingSetBytes / (1024 * 1024)):F0} MB  {p.MainAssembly ?? ""}"));

        return selection;
    }
}
