using DotPulse.Abstractions;
using DotPulse.Abstractions.Configuration;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Pipeline;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;
using DotPulse.Terminal;
using DotPulse.Terminal.Pipeline;
using Microsoft.Extensions.DependencyInjection;

namespace DotPulse.Cli.Commands;

public sealed class WatchCommandHandler(
    IProcessLocator processLocator,
    MetricPipeline pipeline,
    IConfigurationLoader configLoader)
{
    public async Task<int> ExecuteAsync(WatchOptions options, CancellationToken cancellationToken)
    {
        var process = await ResolveProcessAsync(options, cancellationToken);
        if (process is null)
        {
            return ExitCodes.ProcessNotFound;
        }

        DiagnosticConfiguration config;
        try
        {
            config = configLoader.Load(options.ConfigPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Invalid configuration: {ex.Message}");
            return ExitCodes.InvalidConfiguration;
        }

        var plainMode = options.Plain || Console.IsOutputRedirected;
        var dashboard = new TerminalDashboard(plainMode);

        pipeline.StateUpdated += dashboard.UpdateState;

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var runTask = pipeline.RunAsync(
            process,
            options.Interval,
            options.Window,
            !options.NoDiagnostics,
            options.OutputPath,
            config,
            cts.Token);

        var displayTask = dashboard.RunAsync(pipeline, cts.Token);

        try
        {
            await Task.WhenAny(runTask, displayTask);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return ex.Message.Contains("exited", StringComparison.OrdinalIgnoreCase)
                ? ExitCodes.ProcessExited
                : ExitCodes.DiagnosticsUnavailable;
        }
        catch (UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Permission denied. Try running with elevated privileges.");
            return ExitCodes.PermissionDenied;
        }

        return ExitCodes.Success;
    }

    private async Task<ProcessDescriptor?> ResolveProcessAsync(WatchOptions options, CancellationToken cancellationToken)
    {
        if (options.Pid.HasValue)
        {
            var process = await processLocator.GetByIdAsync(options.Pid.Value, cancellationToken);
            if (process is null)
            {
                Console.Error.WriteLine($"Process with PID {options.Pid.Value} was not found.");
            }

            return process;
        }

        var selected = await ProcessPicker.SelectAsync(processLocator, options.ProcessName, cancellationToken);
        if (selected is null)
        {
            Console.Error.WriteLine("No matching .NET process found.");
        }

        return selected;
    }
}

public sealed record WatchOptions(
    int? Pid,
    string? ProcessName,
    TimeSpan Interval,
    TimeSpan Window,
    bool NoDiagnostics,
    bool Plain,
    string? OutputPath,
    string? ConfigPath);
