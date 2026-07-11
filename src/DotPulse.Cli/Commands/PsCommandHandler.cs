using System.Text.Json;
using DotPulse.Abstractions;
using DotPulse.Abstractions.Processes;

namespace DotPulse.Cli.Commands;

public sealed class PsCommandHandler(IProcessLocator processLocator)
{
    public async Task<int> ExecuteAsync(PsOptions options, CancellationToken cancellationToken)
    {
        var processes = await processLocator.ListDotNetProcessesAsync(cancellationToken);

        if (options.Json)
        {
            var json = JsonSerializer.Serialize(processes, new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(json);
            return ExitCodes.Success;
        }

        Console.WriteLine($"{"PID",6}  {"Name",-24}  {"Working Set",12}  {"Started",20}  Main Assembly");
        Console.WriteLine(new string('-', 100));

        foreach (var p in processes)
        {
            var ws = p.WorkingSetBytes.HasValue ? $"{p.WorkingSetBytes.Value / (1024 * 1024):F0} MB" : "N/A";
            var started = p.StartTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? "N/A";
            Console.WriteLine($"{p.ProcessId,6}  {p.ProcessName,-24}  {ws,12}  {started,20}  {p.MainAssembly ?? ""}");
        }

        return ExitCodes.Success;
    }
}

public sealed record PsOptions(bool Json);
