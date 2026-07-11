using DotPulse.Abstractions;
using DotPulse.Abstractions.Configuration;
using DotPulse.Abstractions.Pipeline;
using DotPulse.Abstractions.Recording;
using DotPulse.Terminal;
using DotPulse.Terminal.Pipeline;

namespace DotPulse.Cli.Commands;

public sealed class ReplayCommandHandler(
    ISessionReader sessionReader,
    ISessionReplayer replayer,
    MetricPipeline pipeline,
    IConfigurationLoader configLoader)
{
    public async Task<int> ExecuteAsync(ReplayOptions options, CancellationToken cancellationToken)
    {
        if (!File.Exists(options.RecordingPath))
        {
            Console.Error.WriteLine($"Recording file not found: {options.RecordingPath}");
            return ExitCodes.RecordingNotFound;
        }

        RecordingMetadata metadata;
        try
        {
            metadata = await sessionReader.ReadMetadataAsync(options.RecordingPath, cancellationToken);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("version"))
        {
            Console.Error.WriteLine(ex.Message);
            return ExitCodes.UnsupportedRecordingVersion;
        }

        var config = configLoader.Load(null);
        var plainMode = Console.IsOutputRedirected;
        var dashboard = new TerminalDashboard(plainMode);
        pipeline.StateUpdated += dashboard.UpdateState;

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var samples = replayer.ReplayAsync(
            options.RecordingPath,
            options.Speed,
            options.From,
            options.To,
            cts.Token);

        var runTask = pipeline.RunReplayAsync(
            samples,
            metadata.Process,
            TimeSpan.FromMilliseconds(metadata.SampleIntervalMilliseconds),
            TimeSpan.FromMinutes(1),
            true,
            cts.Token);

        if (options.Pause)
        {
            pipeline.TogglePause();
        }

        var displayTask = dashboard.RunAsync(pipeline, cts.Token);
        await Task.WhenAny(runTask, displayTask);

        return ExitCodes.Success;
    }
}

public sealed record ReplayOptions(
    string RecordingPath,
    double Speed,
    TimeSpan? From,
    TimeSpan? To,
    bool Pause);
