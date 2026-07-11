using System.Threading.Channels;
using DotPulse.Abstractions.Collectors;
using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Pipeline;
using DotPulse.Abstractions.Processes;
using DotPulse.Abstractions.Recording;
using DotPulse.Diagnostics.Metrics;

namespace DotPulse.Terminal.Pipeline;

/// <summary>
/// Coordinates metric collection through a bounded channel.
/// Uses DropOldest full mode so slow rendering never blocks collection indefinitely.
/// </summary>
public sealed class MetricPipeline(
    IRuntimeMetricCollector collector,
    IDiagnosticEngine diagnosticEngine,
    ISessionRecorder recorder,
    DiagnosticConfiguration diagnosticConfig) : IMetricPipeline
{
    private DiagnosticConfiguration _diagnosticConfig = diagnosticConfig;
    private readonly object _stateLock = new();
    private RollingMetricWindow? _window;
    private ProcessDescriptor? _process;
    private ISessionRecorder? _activeRecorder;
    private bool _isPaused;
    private bool _isRecording;
    private bool _diagnosticsEnabled = true;
    private DashboardView _activeView = DashboardView.Overview;
    private List<DiagnosticFinding> _findings = [];

    public DashboardState CurrentState { get; private set; } = CreateEmptyState();

    public event Action<DashboardState>? StateUpdated;

    public async Task RunAsync(
        ProcessDescriptor process,
        TimeSpan refreshInterval,
        TimeSpan windowDuration,
        bool diagnosticsEnabled,
        string? recordingPath,
        DiagnosticConfiguration? configOverride,
        CancellationToken cancellationToken)
    {
        _process = process;
        _window = new RollingMetricWindow(windowDuration);
        _diagnosticsEnabled = diagnosticsEnabled;
        if (configOverride is not null)
        {
            _diagnosticConfig = configOverride;
        }

        if (recordingPath is not null)
        {
            await StartRecordingAsync(process, refreshInterval, recordingPath, cancellationToken);
        }

        // Bounded channel with DropOldest: collection must not block on slow consumers
        var channel = Channel.CreateBounded<MetricSample>(new BoundedChannelOptions(1024)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true
        });

        var collectTask = PumpCollectorAsync(process.ProcessId, refreshInterval, channel.Writer, cancellationToken);
        var processTask = ProcessChannelAsync(channel.Reader, refreshInterval, cancellationToken);

        await Task.WhenAny(collectTask, processTask);
        channel.Writer.TryComplete();

        try
        {
            await Task.WhenAll(collectTask, processTask);
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }

        if (_isRecording)
        {
            await StopRecordingAsync(cancellationToken);
        }
    }

    public Task RunReplayAsync(
        IAsyncEnumerable<MetricSample> samples,
        ProcessDescriptor process,
        TimeSpan refreshInterval,
        TimeSpan windowDuration,
        bool diagnosticsEnabled,
        CancellationToken cancellationToken)
    {
        _process = process;
        _window = new RollingMetricWindow(windowDuration);
        _diagnosticsEnabled = diagnosticsEnabled;

        return ProcessReplayAsync(samples, refreshInterval, cancellationToken);
    }

    public void TogglePause()
    {
        lock (_stateLock)
        {
            _isPaused = !_isPaused;
        }
    }

    public void ToggleRecording(string outputPath)
    {
        lock (_stateLock)
        {
            if (_isRecording)
            {
                _ = StopRecordingAsync(CancellationToken.None);
            }
            else
            {
                _ = StartRecordingAsync(_process!, TimeSpan.FromSeconds(1), outputPath, CancellationToken.None);
            }
        }
    }

    public void ToggleDiagnostics()
    {
        lock (_stateLock)
        {
            _diagnosticsEnabled = !_diagnosticsEnabled;
        }
    }

    public void SetView(DashboardView view)
    {
        lock (_stateLock)
        {
            _activeView = view;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_isRecording)
        {
            await StopRecordingAsync(CancellationToken.None);
        }
    }

    private async Task PumpCollectorAsync(
        int processId, TimeSpan interval, ChannelWriter<MetricSample> writer, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var sample in collector.CollectAsync(processId, interval, cancellationToken))
            {
                await writer.WriteAsync(sample, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task ProcessChannelAsync(
        ChannelReader<MetricSample> reader, TimeSpan refreshInterval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(refreshInterval);

        while (!cancellationToken.IsCancellationRequested)
        {
            while (reader.TryRead(out var sample))
            {
                if (!_isPaused)
                {
                    _window!.Add(sample);
                    if (_isRecording && _activeRecorder is not null)
                    {
                        await _activeRecorder.WriteSampleAsync(sample, cancellationToken);
                    }
                }
            }

            UpdateState();

            try
            {
                await timer.WaitForNextTickAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ProcessReplayAsync(
        IAsyncEnumerable<MetricSample> samples, TimeSpan refreshInterval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(refreshInterval);

        await foreach (var sample in samples.WithCancellation(cancellationToken))
        {
            if (!_isPaused)
            {
                _window!.Add(sample);
            }

            UpdateState();

            try
            {
                await timer.WaitForNextTickAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void UpdateState()
    {
        if (_window is null || _process is null)
        {
            return;
        }

        var trends = TrendCalculator.CalculateAll(_window);
        var snapshot = _window.GetLatestSnapshot();

        if (_diagnosticsEnabled)
        {
            var context = new DiagnosticContext(_window, trends, DateTimeOffset.UtcNow, _diagnosticConfig);
            _findings = diagnosticEngine.Evaluate(context).ToList();
        }
        else
        {
            _findings = [];
        }

        lock (_stateLock)
        {
            CurrentState = new DashboardState(
                _process, snapshot, trends, _findings,
                _isPaused, _isRecording, _diagnosticsEnabled, _activeView);
        }

        StateUpdated?.Invoke(CurrentState);
    }

    private async Task StartRecordingAsync(
        ProcessDescriptor process, TimeSpan interval, string path, CancellationToken cancellationToken)
    {
        _activeRecorder = recorder;
        await recorder.StartAsync(process, interval, path, cancellationToken);
        _isRecording = true;
    }

    private async Task StopRecordingAsync(CancellationToken cancellationToken)
    {
        if (_activeRecorder is not null)
        {
            await _activeRecorder.StopAsync(cancellationToken);
            _activeRecorder = null;
        }

        _isRecording = false;
    }

    private static DashboardState CreateEmptyState() =>
        new(
            new ProcessDescriptor(0, "unknown", null, null, null, null),
            new RuntimeSnapshot(DateTimeOffset.UtcNow, new Dictionary<MetricKind, double>()),
            new Dictionary<MetricKind, MetricTrend>(),
            [],
            false, false, true, DashboardView.Overview);
}
