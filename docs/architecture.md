# Architecture

## Overview

DotPulse follows a pipeline architecture that separates collection, analysis, persistence, and rendering.

```mermaid
flowchart LR
    Process[Running .NET Process]
    Collector[EventPipe Collector]
    Channel[Bounded Metric Channel]
    Window[Rolling Metric Window]
    Diagnostics[Diagnostic Rule Engine]
    Recorder[Session Recorder]
    Terminal[Terminal Dashboard]

    Process --> Collector
    Collector --> Channel
    Channel --> Window
    Channel --> Recorder
    Window --> Diagnostics
    Window --> Terminal
    Diagnostics --> Terminal
    Diagnostics --> Recorder
```

## Project structure

| Project | Responsibility |
|---------|---------------|
| `DotPulse.Abstractions` | Domain models, interfaces, shared contracts |
| `DotPulse.Collectors.Diagnostics` | Process discovery, EventPipe collection, counter mapping |
| `DotPulse.Diagnostics` | Rolling windows, trend calculation, diagnostic rules |
| `DotPulse.Recording` | JSON Lines recording format, replay, comparison |
| `DotPulse.Terminal` | Spectre.Console dashboard, process picker, metric pipeline |
| `DotPulse.Cli` | Command parsing, DI, command handlers, exit codes |
| `DotPulse.SampleApi` | Demo API for triggering diagnostic conditions |

## Bounded channel design

Metric collection writes to a bounded `Channel<MetricSample>` with `BoundedChannelFullMode.DropOldest`.

**Why DropOldest?** Slow terminal rendering or diagnostic evaluation must never block EventPipe collection indefinitely. When the channel is full, the oldest sample is discarded rather than blocking the collector. This ensures the collector keeps pace with the runtime even under UI backpressure.

Rendering aggregates samples on a configured refresh interval rather than updating per-event.

## Why diagnostics does not depend on the terminal

The diagnostic engine (`DotPulse.Diagnostics`) evaluates rules against metric windows and trends without any knowledge of Spectre.Console or terminal rendering. This separation provides:

1. **Testability** — rules are unit tested with synthetic metric windows
2. **Replay parity** — the same engine evaluates live and recorded sessions
3. **Comparison** — recordings are analysed without a terminal
4. **Plain mode** — diagnostics work in CI/log output without a dashboard

The terminal project consumes diagnostic findings as data and renders them; it never influences rule logic.

## Dependency injection

Services are registered via `Microsoft.Extensions.DependencyInjection`:

- Collectors: `IProcessLocator`, `IRuntimeMetricCollector`
- Diagnostics: `IDiagnosticEngine`, `IDiagnosticRule` (×8), `IConfigurationLoader`
- Recording: `ISessionRecorder`, `ISessionReader`, `ISessionReplayer`, `IRecordingComparer`
- Terminal: `MetricPipeline`, `TerminalDashboard`
- CLI: command handlers as singletons

## Replay architecture

Replay feeds recorded samples through the same `MetricPipeline` used for live monitoring. The diagnostic engine, rolling window, and dashboard renderer are identical code paths — no separate replay implementation exists.

## Comparison ranking

Regressions are ranked by absolute percentage change for metrics where higher values indicate worse health (exceptions, queue length, allocation rate, Gen 2 collections, lock contention, memory). Metrics where increases are neutral or positive (completed work rate, thread count) are not automatically flagged as regressions.
