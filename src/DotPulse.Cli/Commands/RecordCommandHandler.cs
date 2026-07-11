using DotPulse.Abstractions;
using DotPulse.Abstractions.Collectors;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;
using DotPulse.Terminal;

namespace DotPulse.Cli.Commands;

public sealed class RecordCommandHandler(
    IProcessLocator processLocator,
    IRuntimeMetricCollector collector,
    ISessionRecorder recorder)
{
    public async Task<int> ExecuteAsync(RecordOptions options, CancellationToken cancellationToken)
    {
        ProcessDescriptor? process;
        if (options.Pid.HasValue)
        {
            process = await processLocator.GetByIdAsync(options.Pid.Value, cancellationToken);
        }
        else
        {
            process = await ProcessPicker.SelectAsync(processLocator, options.ProcessName, cancellationToken);
        }

        if (process is null)
        {
            Console.Error.WriteLine("Process not found.");
            return ExitCodes.ProcessNotFound;
        }

        var outputPath = options.OutputPath
            ?? $"{process.ProcessName.ToLowerInvariant()}-{DateTime.Now:yyyy-MM-dd-HHmmss}.dotpulse";

        await recorder.StartAsync(process, options.Interval, outputPath, cancellationToken);
        Console.WriteLine($"Recording {process.ProcessName} (PID {process.ProcessId}) to {outputPath} for {options.Duration}...");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(options.Duration);

        try
        {
            await foreach (var sample in collector.CollectAsync(process.ProcessId, options.Interval, cts.Token))
            {
                await recorder.WriteSampleAsync(sample, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Duration elapsed
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            await recorder.StopAsync(cancellationToken);
            return ex.Message.Contains("exited", StringComparison.OrdinalIgnoreCase)
                ? ExitCodes.ProcessExited
                : ExitCodes.DiagnosticsUnavailable;
        }
        catch (UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Permission denied. Try running with elevated privileges.");
            await recorder.StopAsync(cancellationToken);
            return ExitCodes.PermissionDenied;
        }

        await recorder.StopAsync(cancellationToken);
        Console.WriteLine($"Recording saved to {outputPath}");
        return ExitCodes.Success;
    }
}

public sealed record RecordOptions(
    int? Pid,
    string? ProcessName,
    TimeSpan Duration,
    TimeSpan Interval,
    string? OutputPath);
