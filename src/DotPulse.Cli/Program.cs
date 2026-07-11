using DotPulse.Abstractions;
using DotPulse.Abstractions.Pipeline;
using DotPulse.Abstractions.Time;
using DotPulse.Cli.Commands;
using DotPulse.Collectors.Diagnostics;
using DotPulse.Diagnostics;
using DotPulse.Recording;
using DotPulse.Terminal;
using DotPulse.Terminal.Pipeline;
using Microsoft.Extensions.DependencyInjection;
using System.CommandLine;
using System.CommandLine.Invocation;

namespace DotPulse.Cli;

public static class Program
{
    private static bool _verbose;

    public static async Task<int> Main(string[] args)
    {
        var root = new RootCommand("DotPulse — interactive .NET process monitoring and diagnostics");

        var verboseOption = new Option<bool>("--verbose", "Show detailed error information including stack traces");
        root.AddGlobalOption(verboseOption);

        root.AddCommand(CreatePsCommand());
        root.AddCommand(CreateWatchCommand());
        root.AddCommand(CreateRecordCommand());
        root.AddCommand(CreateReplayCommand());
        root.AddCommand(CreateCompareCommand());
        root.AddCommand(CreateExportCommand());

        root.SetHandler((InvocationContext ctx) =>
        {
            _verbose = ctx.ParseResult.GetValueForOption(verboseOption);
        });

        try
        {
            return await root.InvokeAsync(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            if (_verbose)
            {
                Console.Error.WriteLine(ex.ToString());
            }

            return ExitCodes.GeneralError;
        }
    }

    private static Command CreatePsCommand()
    {
        var jsonOption = new Option<bool>("--json", "Output as JSON");
        var cmd = new Command("ps", "List running .NET processes");
        cmd.AddOption(jsonOption);
        cmd.SetHandler(async (InvocationContext ctx) =>
        {
            var handler = Services.GetRequiredService<PsCommandHandler>();
            ctx.ExitCode = await handler.ExecuteAsync(
                new PsOptions(ctx.ParseResult.GetValueForOption(jsonOption)),
                ctx.GetCancellationToken());
        });
        return cmd;
    }

    private static Command CreateWatchCommand()
    {
        var pidOption = new Option<int?>("--pid", "Process ID to monitor");
        var processOption = new Option<string?>("--process", "Process name to monitor");
        var intervalOption = new Option<string>("--interval", () => "1s", "Refresh interval");
        var windowOption = new Option<string>("--window", () => "60s", "Metric window duration");
        var noDiagnosticsOption = new Option<bool>("--no-diagnostics", "Disable diagnostic engine");
        var plainOption = new Option<bool>("--plain", "Plain text output for logs/CI");
        var outputOption = new Option<string?>("--output", "Record session to file");
        var configOption = new Option<string?>("--config", "Diagnostic configuration file");

        var cmd = new Command("watch", "Monitor a .NET process with live dashboard");
        cmd.AddOption(pidOption);
        cmd.AddOption(processOption);
        cmd.AddOption(intervalOption);
        cmd.AddOption(windowOption);
        cmd.AddOption(noDiagnosticsOption);
        cmd.AddOption(plainOption);
        cmd.AddOption(outputOption);
        cmd.AddOption(configOption);

        cmd.SetHandler(async (InvocationContext ctx) =>
        {
            var interval = ctx.ParseResult.GetValueForOption(intervalOption)!;
            var window = ctx.ParseResult.GetValueForOption(windowOption)!;

            if (!TryParseDuration(interval, out var intervalTs) || !TryParseDuration(window, out var windowTs))
            {
                ctx.ExitCode = ExitCodes.InvalidArguments;
                return;
            }

            var handler = Services.GetRequiredService<WatchCommandHandler>();
            ctx.ExitCode = await handler.ExecuteAsync(
                new WatchOptions(
                    ctx.ParseResult.GetValueForOption(pidOption),
                    ctx.ParseResult.GetValueForOption(processOption),
                    intervalTs, windowTs,
                    ctx.ParseResult.GetValueForOption(noDiagnosticsOption),
                    ctx.ParseResult.GetValueForOption(plainOption),
                    ctx.ParseResult.GetValueForOption(outputOption),
                    ctx.ParseResult.GetValueForOption(configOption)),
                ctx.GetCancellationToken());
        });

        return cmd;
    }

    private static Command CreateRecordCommand()
    {
        var pidOption = new Option<int?>("--pid", "Process ID to record");
        var processOption = new Option<string?>("--process", "Process name to record");
        var durationOption = new Option<string>("--duration", () => "5m", "Recording duration");
        var intervalOption = new Option<string>("--interval", () => "1s", "Sample interval");
        var outputOption = new Option<string?>("--output", "Output file path");

        var cmd = new Command("record", "Record a monitoring session");
        cmd.AddOption(pidOption);
        cmd.AddOption(processOption);
        cmd.AddOption(durationOption);
        cmd.AddOption(intervalOption);
        cmd.AddOption(outputOption);

        cmd.SetHandler(async (InvocationContext ctx) =>
        {
            var duration = ctx.ParseResult.GetValueForOption(durationOption)!;
            var interval = ctx.ParseResult.GetValueForOption(intervalOption)!;

            if (!TryParseDuration(duration, out var durationTs) || !TryParseDuration(interval, out var intervalTs))
            {
                ctx.ExitCode = ExitCodes.InvalidArguments;
                return;
            }

            var handler = Services.GetRequiredService<RecordCommandHandler>();
            ctx.ExitCode = await handler.ExecuteAsync(
                new RecordOptions(
                    ctx.ParseResult.GetValueForOption(pidOption),
                    ctx.ParseResult.GetValueForOption(processOption),
                    durationTs, intervalTs,
                    ctx.ParseResult.GetValueForOption(outputOption)),
                ctx.GetCancellationToken());
        });

        return cmd;
    }

    private static Command CreateReplayCommand()
    {
        var recordingArg = new Argument<string>("recording", "Path to .dotpulse recording file");
        var speedOption = new Option<double>("--speed", () => 1.0, "Playback speed multiplier");
        var fromOption = new Option<string?>("--from", "Start offset (e.g. 1m)");
        var toOption = new Option<string?>("--to", "End offset (e.g. 3m)");
        var pauseOption = new Option<bool>("--pause", "Start paused");

        var cmd = new Command("replay", "Replay a recorded monitoring session");
        cmd.AddArgument(recordingArg);
        cmd.AddOption(speedOption);
        cmd.AddOption(fromOption);
        cmd.AddOption(toOption);
        cmd.AddOption(pauseOption);

        cmd.SetHandler(async (InvocationContext ctx) =>
        {
            TimeSpan? fromTs = null;
            TimeSpan? toTs = null;

            var from = ctx.ParseResult.GetValueForOption(fromOption);
            if (from is not null)
            {
                if (!TryParseDuration(from, out var f))
                {
                    ctx.ExitCode = ExitCodes.InvalidArguments;
                    return;
                }

                fromTs = f;
            }

            var to = ctx.ParseResult.GetValueForOption(toOption);
            if (to is not null)
            {
                if (!TryParseDuration(to, out var t))
                {
                    ctx.ExitCode = ExitCodes.InvalidArguments;
                    return;
                }

                toTs = t;
            }

            var handler = Services.GetRequiredService<ReplayCommandHandler>();
            ctx.ExitCode = await handler.ExecuteAsync(
                new ReplayOptions(
                    ctx.ParseResult.GetValueForArgument(recordingArg),
                    ctx.ParseResult.GetValueForOption(speedOption),
                    fromTs, toTs,
                    ctx.ParseResult.GetValueForOption(pauseOption)),
                ctx.GetCancellationToken());
        });

        return cmd;
    }

    private static Command CreateCompareCommand()
    {
        var baselineArg = new Argument<string>("baseline", "Baseline recording");
        var incidentArg = new Argument<string>("incident", "Incident recording");
        var jsonOption = new Option<bool>("--json", "Output as JSON");

        var cmd = new Command("compare", "Compare two recorded sessions");
        cmd.AddArgument(baselineArg);
        cmd.AddArgument(incidentArg);
        cmd.AddOption(jsonOption);

        cmd.SetHandler(async (InvocationContext ctx) =>
        {
            var handler = Services.GetRequiredService<CompareCommandHandler>();
            ctx.ExitCode = await handler.ExecuteAsync(
                new CompareOptions(
                    ctx.ParseResult.GetValueForArgument(baselineArg),
                    ctx.ParseResult.GetValueForArgument(incidentArg),
                    ctx.ParseResult.GetValueForOption(jsonOption)),
                ctx.GetCancellationToken());
        });

        return cmd;
    }

    private static Command CreateExportCommand()
    {
        var recordingArg = new Argument<string>("recording", "Path to .dotpulse recording file");
        var formatOption = new Option<string>("--format", () => "json", "Export format (json, csv, markdown)");

        var cmd = new Command("export", "Export a recording to another format");
        cmd.AddArgument(recordingArg);
        cmd.AddOption(formatOption);

        cmd.SetHandler(async (InvocationContext ctx) =>
        {
            var handler = Services.GetRequiredService<ExportCommandHandler>();
            ctx.ExitCode = await handler.ExecuteAsync(
                new ExportOptions(
                    ctx.ParseResult.GetValueForArgument(recordingArg),
                    ctx.ParseResult.GetValueForOption(formatOption)!),
                ctx.GetCancellationToken());
        });

        return cmd;
    }

    private static bool TryParseDuration(string input, out TimeSpan duration)
    {
        try
        {
            duration = DurationParser.Parse(input);
            return true;
        }
        catch (FormatException ex)
        {
            Console.Error.WriteLine(ex.Message);
            duration = default;
            return false;
        }
    }

    private static readonly ServiceProvider Services = BuildServices();

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddDotPulseCollectors();
        services.AddDotPulseDiagnostics();
        services.AddDotPulseRecording();
        services.AddDotPulseTerminal();
        services.AddSingleton<IMetricPipeline>(sp => sp.GetRequiredService<MetricPipeline>());
        services.AddSingleton<PsCommandHandler>();
        services.AddSingleton<WatchCommandHandler>();
        services.AddSingleton<RecordCommandHandler>();
        services.AddSingleton<ReplayCommandHandler>();
        services.AddSingleton<CompareCommandHandler>();
        services.AddSingleton<ExportCommandHandler>();
        return services.BuildServiceProvider();
    }
}
