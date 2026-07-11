using DotPulse.Abstractions.Diagnostics;
using DotPulse.Abstractions.Metrics;
using DotPulse.Abstractions.Pipeline;
using DotPulse.Abstractions.Processes;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace DotPulse.Terminal;

/// <summary>Interactive Spectre.Console dashboard for live monitoring and replay.</summary>
public sealed class TerminalDashboard
{
    private readonly bool _plainMode;
    private readonly bool _useUnicode;
    private DashboardState _state;
    private bool _running = true;
    private bool _paused;

    public TerminalDashboard(bool plainMode)
    {
        _plainMode = plainMode;
        _useUnicode = !plainMode && AnsiConsole.Profile.Capabilities.Unicode;
        _state = new DashboardState(
            new ProcessDescriptor(0, "unknown", null, null, null, null),
            new RuntimeSnapshot(DateTimeOffset.UtcNow, new Dictionary<MetricKind, double>()),
            new Dictionary<MetricKind, MetricTrend>(),
            [], false, false, true, DashboardView.Overview);
    }

    public bool IsRunning => _running;
    public bool IsPaused => _paused;

    public void UpdateState(DashboardState state) => _state = state;

    public async Task RunAsync(
        IMetricPipeline pipeline,
        CancellationToken cancellationToken,
        Action<DashboardView>? onViewChange = null)
    {
        if (_plainMode)
        {
            await RunPlainAsync(pipeline, cancellationToken);
            return;
        }

        pipeline.StateUpdated += UpdateState;

        await AnsiConsole.Live(CreateLayout())
            .AutoClear(false)
            .StartAsync(async ctx =>
            {
                var inputTask = HandleKeyboardAsync(pipeline, onViewChange, cancellationToken);

                while (_running && !cancellationToken.IsCancellationRequested)
                {
                    ctx.UpdateTarget(CreateLayout());
                    await Task.Delay(250, cancellationToken);
                }

                _running = false;
                try
                {
                    await inputTask;
                }
                catch (OperationCanceledException)
                {
                    // Expected
                }
            });
    }

    private async Task RunPlainAsync(IMetricPipeline pipeline, CancellationToken cancellationToken)
    {
        pipeline.StateUpdated += state =>
        {
            WritePlainLine(state);
        };

        while (!cancellationToken.IsCancellationRequested && _running)
        {
            await Task.Delay(1000, cancellationToken);
        }
    }

    private void WritePlainLine(DashboardState state)
    {
        var s = state.Snapshot.Values;
        var cpu = GetVal(s, MetricKind.CpuUsage);
        var heap = GetVal(s, MetricKind.GcHeapSize) / (1024 * 1024);
        var alloc = GetVal(s, MetricKind.AllocationRate) / (1024 * 1024);
        var queue = GetVal(s, MetricKind.ThreadPoolQueueLength);
        var exceptions = GetVal(s, MetricKind.ExceptionRate);

        Console.WriteLine(
            $"{state.Snapshot.Timestamp:O} cpu={cpu:F1}% heap={heap:F0}MB alloc={alloc:F0}MB/s queue={queue:F0} exceptions={exceptions:F0}/min");

        foreach (var finding in state.Findings)
        {
            Console.WriteLine($"{state.Snapshot.Timestamp:O} {finding.Severity.ToString().ToUpperInvariant()} {finding.Code} {finding.Summary}");
        }
    }

    private async Task HandleKeyboardAsync(
        IMetricPipeline pipeline,
        Action<DashboardView>? onViewChange,
        CancellationToken cancellationToken)
    {
        while (_running && !cancellationToken.IsCancellationRequested)
        {
            if (!Console.KeyAvailable)
            {
                await Task.Delay(50, cancellationToken);
                continue;
            }

            var key = Console.ReadKey(true);
            switch (char.ToLowerInvariant(key.KeyChar))
            {
                case 'q':
                    _running = false;
                    break;
                case 'p':
                    pipeline.TogglePause();
                    _paused = !_paused;
                    break;
                case 'r':
                    var path = $"{_state.Process.ProcessName}-{DateTime.Now:yyyy-MM-dd-HHmmss}.dotpulse";
                    pipeline.ToggleRecording(path);
                    break;
                case 'd':
                    pipeline.ToggleDiagnostics();
                    break;
                case '1':
                    pipeline.SetView(DashboardView.Overview);
                    onViewChange?.Invoke(DashboardView.Overview);
                    break;
                case '2':
                    pipeline.SetView(DashboardView.GcDetails);
                    onViewChange?.Invoke(DashboardView.GcDetails);
                    break;
                case '3':
                    pipeline.SetView(DashboardView.ThreadPoolDetails);
                    onViewChange?.Invoke(DashboardView.ThreadPoolDetails);
                    break;
                case '4':
                    pipeline.SetView(DashboardView.Diagnostics);
                    onViewChange?.Invoke(DashboardView.Diagnostics);
                    break;
                case '?':
                    ShowHelp();
                    break;
            }
        }
    }

    private void ShowHelp()
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[grey]q[/] Quit  [grey]p[/] Pause  [grey]r[/] Record  [grey]d[/] Toggle diagnostics");
        AnsiConsole.MarkupLine("[grey]1[/] Overview  [grey]2[/] GC  [grey]3[/] ThreadPool  [grey]4[/] Diagnostics");
    }

    private IRenderable CreateLayout()
    {
        var width = AnsiConsole.Console.Profile.Width;
        return width switch
        {
            < 60 => CreateNarrowLayout(),
            < 100 => CreateMediumLayout(),
            _ => CreateWideLayout()
        };
    }

    private Panel CreateWideLayout()
    {
        var header = CreateHeader();
        var topRow = new Columns([
            CreateMetricPanel("CPU", FormatCpu(), CreateBar(MetricKind.CpuUsage), FormatTrend(MetricKind.CpuUsage)),
            CreateMetricPanel("Memory", FormatMemory(), CreateBar(MetricKind.WorkingSet), FormatMemoryTrend()),
            CreateMetricPanel("Uptime", FormatUptime(), new Markup("[grey]Runtime .NET[/]"), new Markup(""))
        ]);

        var runtimePanel = CreateRuntimePanel();
        var threadPoolPanel = CreateThreadPoolPanel();
        var middleRow = new Columns([runtimePanel, threadPoolPanel]);

        var trendsPanel = CreateTrendsPanel();
        var diagnosticsPanel = CreateDiagnosticsPanel();

        var grid = new Grid();
        grid.AddColumn(new GridColumn().PadRight(1));
        grid.AddRow(header);
        grid.AddRow(topRow);
        grid.AddRow(middleRow);
        grid.AddRow(trendsPanel);
        grid.AddRow(diagnosticsPanel);

        var status = _paused ? " [yellow]PAUSED[/]" : " [green]LIVE[/]";
        return new Panel(grid)
            .Header($"[bold]DotPulse[/] — {_state.Process.ProcessName} — PID {_state.Process.ProcessId}{status}")
            .Border(BoxBorder.Rounded)
            .Expand();
    }

    private Panel CreateMediumLayout()
    {
        var grid = new Grid();
        grid.AddColumn(new GridColumn());
        grid.AddRow(CreateHeader());
        grid.AddRow(CreateRuntimePanel());
        grid.AddRow(CreateThreadPoolPanel());
        grid.AddRow(CreateTrendsPanel());
        grid.AddRow(CreateDiagnosticsPanel());

        return new Panel(grid)
            .Header($"[bold]DotPulse[/] — {_state.Process.ProcessName} — PID {_state.Process.ProcessId}")
            .Border(BoxBorder.Rounded)
            .Expand();
    }

    private Panel CreateNarrowLayout()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"CPU: {FormatCpu()}");
        sb.AppendLine($"Memory: {FormatMemory()}");
        sb.AppendLine($"Heap: {FormatHeap()}");
        sb.AppendLine($"Queue: {FormatQueue()}");
        sb.AppendLine($"Exceptions: {FormatExceptions()}");

        foreach (var finding in _state.Findings.Take(3))
        {
            sb.AppendLine($"{GetSeverityIcon(finding.Severity)} {finding.Summary}");
        }

        return new Panel(new Markup(sb.ToString()))
            .Header($"DotPulse — {_state.Process.ProcessName}")
            .Border(BoxBorder.Rounded);
    }

    private Markup CreateHeader() => new Markup("");

    private Panel CreateMetricPanel(string label, string value, IRenderable bar, IRenderable trend)
    {
        var grid = new Grid();
        grid.AddColumn(new GridColumn().PadRight(2));
        grid.AddColumn(new GridColumn());
        grid.AddRow(new Markup($"[bold]{label}[/]"), new Markup(value));
        grid.AddRow(new Markup(""), bar);
        grid.AddRow(new Markup(""), trend);
        return new Panel(grid).Border(BoxBorder.None);
    }

    private Panel CreateRuntimePanel()
    {
        var table = new Table().HideHeaders().Border(TableBorder.None);
        table.AddColumn("Label");
        table.AddColumn("Value");
        table.AddRow("GC heap", FormatHeap());
        table.AddRow("Allocation", FormatAllocation());
        table.AddRow("Gen 2 GC", FormatGen2());
        table.AddRow("Exceptions", FormatExceptions());

        return new Panel(table).Header("[bold]Runtime[/]").Border(BoxBorder.Rounded);
    }

    private Panel CreateThreadPoolPanel()
    {
        var table = new Table().HideHeaders().Border(TableBorder.None);
        table.AddColumn("Label");
        table.AddColumn("Value");
        table.AddRow("Threads", FormatThreads());
        table.AddRow("Queue", FormatQueue());
        table.AddRow("Completed", FormatCompleted());
        table.AddRow("Timers", FormatTimers());

        return new Panel(table).Header("[bold]ThreadPool[/]").Border(BoxBorder.Rounded);
    }

    private Panel CreateTrendsPanel()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"CPU          {CreateSparkline(MetricKind.CpuUsage)}");
        sb.AppendLine($"Heap         {CreateSparkline(MetricKind.GcHeapSize)}");
        sb.AppendLine($"Queue        {CreateSparkline(MetricKind.ThreadPoolQueueLength)}");

        return new Panel(new Markup(sb.ToString()))
            .Header("[bold]Metric trends[/]")
            .Border(BoxBorder.Rounded);
    }

    private Panel CreateDiagnosticsPanel()
    {
        if (_state.Findings.Count == 0)
        {
            return new Panel(new Markup("[grey]No diagnostic findings[/]"))
                .Header("[bold]Diagnostics[/]")
                .Border(BoxBorder.Rounded);
        }

        var sb = new System.Text.StringBuilder();
        foreach (var finding in _state.Findings.Take(5))
        {
            sb.AppendLine($"{GetSeverityIcon(finding.Severity)} [bold]{finding.Summary}[/]");
            sb.AppendLine($"  {finding.Explanation}");
            if (finding.SuggestedActions.Count > 0)
            {
                sb.AppendLine($"  [grey]Suggested:[/] {finding.SuggestedActions[0].Title}");
            }

            sb.AppendLine();
        }

        return new Panel(new Markup(sb.ToString()))
            .Header("[bold]Diagnostics[/]")
            .Border(BoxBorder.Rounded);
    }

    private BarChart CreateBar(MetricKind metric)
    {
        var value = GetVal(_state.Snapshot.Values, metric);
        var max = metric == MetricKind.CpuUsage ? 100 : value * 1.5;
        if (max <= 0)
        {
            max = 1;
        }

        var chart = new BarChart().Width(20);
        chart.AddItem(" ", value, Color.Blue);
        return chart;
    }

    private string CreateSparkline(MetricKind metric)
    {
        if (!_state.Trends.TryGetValue(metric, out var trend))
        {
            return _useUnicode ? "▁▁▁▁▁▁▁▁" : "--------";
        }

        var chars = _useUnicode
            ? new[] { '▁', '▂', '▃', '▄', '▅', '▆', '▇', '█' }
            : new[] { '_', '.', ':', '-', '=', '+', '*', '#' };

        var range = trend.Maximum - trend.Minimum;
        if (range <= 0)
        {
            range = 1;
        }

        var level = (int)((trend.Current - trend.Minimum) / range * 7);
        level = Math.Clamp(level, 0, 7);

        return new string(chars[level], 8);
    }

    private string GetSeverityIcon(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Critical => _useUnicode ? "🔴" : "[red]!![/]",
        DiagnosticSeverity.Warning => _useUnicode ? "⚠" : "[yellow]![/]",
        _ => _useUnicode ? "ℹ" : "[blue]i[/]"
    };

    private double GetVal(IReadOnlyDictionary<MetricKind, double> values, MetricKind kind) =>
        values.GetValueOrDefault(kind);

    private string FormatCpu() => $"{GetVal(_state.Snapshot.Values, MetricKind.CpuUsage):F0}%";
    private string FormatMemory() => $"{GetVal(_state.Snapshot.Values, MetricKind.WorkingSet) / (1024 * 1024):F0} MB";
    private string FormatHeap() => $"{GetVal(_state.Snapshot.Values, MetricKind.GcHeapSize) / (1024 * 1024):F0} MB";
    private string FormatAllocation() => $"{GetVal(_state.Snapshot.Values, MetricKind.AllocationRate) / (1024 * 1024):F0} MB/s";
    private string FormatGen2() => $"{GetVal(_state.Snapshot.Values, MetricKind.Gen2Collections):F0}/min";
    private string FormatExceptions() => $"{GetVal(_state.Snapshot.Values, MetricKind.ExceptionRate):F0}/min";
    private string FormatThreads() => $"{GetVal(_state.Snapshot.Values, MetricKind.ThreadPoolThreadCount):F0}";
    private string FormatQueue()
    {
        var q = GetVal(_state.Snapshot.Values, MetricKind.ThreadPoolQueueLength);
        return q > 100 ? $"[yellow]{q:F0} ⚠[/]" : $"{q:F0}";
    }

    private string FormatCompleted() => $"{GetVal(_state.Snapshot.Values, MetricKind.ThreadPoolCompletedItems):N0}/s";
    private string FormatTimers() => $"{GetVal(_state.Snapshot.Values, MetricKind.TimerCount):F0}";

    private string FormatUptime()
    {
        var seconds = GetVal(_state.Snapshot.Values, MetricKind.ProcessUptimeSeconds);
        var ts = TimeSpan.FromSeconds(seconds);
        return ts.ToString(@"hh\:mm\:ss");
    }

    private Markup FormatTrend(MetricKind metric)
    {
        if (!_state.Trends.TryGetValue(metric, out var trend))
        {
            return new Markup("");
        }

        var arrow = trend.Direction switch
        {
            TrendDirection.Rising => _useUnicode ? "↑" : "+",
            TrendDirection.Falling => _useUnicode ? "↓" : "-",
            _ => _useUnicode ? "→" : "="
        };

        return new Markup($"{arrow} {Math.Abs(trend.PercentageChange):F0}%");
    }

    private Markup FormatMemoryTrend()
    {
        if (!_state.Trends.TryGetValue(MetricKind.WorkingSet, out var trend))
        {
            return new Markup("");
        }

        var mbPerMin = trend.RatePerSecond * 60 / (1024 * 1024);
        return new Markup($"{(mbPerMin >= 0 ? "+" : "")}{mbPerMin:F0} MB/min");
    }
}
