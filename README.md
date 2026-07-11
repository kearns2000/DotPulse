# DotPulse

[![CI](https://github.com/kearns2000/DotPulse/actions/workflows/ci.yml/badge.svg)](https://github.com/kearns2000/DotPulse/actions/workflows/ci.yml)
![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![C# latest](https://img.shields.io/badge/C%23-latest-239120?logo=csharp&logoColor=white)
![Tests](https://img.shields.io/badge/tests-32%20passing-brightgreen)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20macOS%20%7C%20Linux-lightgrey)
![dotnet tool](https://img.shields.io/badge/dotnet%20tool-dotpulse-blue)

DotPulse is an interactive terminal-based monitoring and diagnostics tool for live .NET processes. It combines live metrics (`top`), runtime counters (`dotnet-counters`), and incident investigation into a single focused CLI.

## What it does

- Attach to running local .NET processes
- Display a live terminal dashboard with CPU, memory, GC, ThreadPool, and exception metrics
- Analyse metric trends over rolling time windows
- Detect common runtime failure patterns with evidence-backed diagnostics
- Record monitoring sessions for later replay
- Compare healthy vs unhealthy sessions

## Terminal dashboard example

```
┌─ DotPulse — DotPulse.SampleApi — PID 18420 ───────────── LIVE ─┐
│ CPU      74%       ███████████████░░░░░     ↑ 18%              │
│ Memory   812 MB    ████████████░░░░░░░      +96 MB/min         │
│ Uptime   01:42:18  Runtime .NET                                │
├──────────────────────────┬─────────────────────────────────────┤
│ Runtime                  │ ThreadPool                          │
│ GC heap       684 MB     │ Threads             42              │
│ Allocation     142 MB/s  │ Queue              238 ⚠            │
│ Gen 2 GC         8/min   │ Completed       14,882/s            │
│ Exceptions      94/min   │ Timers              186             │
├──────────────────────────┴─────────────────────────────────────┤
│ Metric trends                                                  │
│ CPU          ▁▂▃▃▄▆▇█▇▆                                        │
│ Heap         ▁▁▂▃▄▅▆▇█                                         │
│ Queue        ▁▁▁▂▄▆███                                         │
├────────────────────────────────────────────────────────────────┤
│ Diagnostics                                                    │
│ ⚠ Probable ThreadPool starvation                               │
│ Queue length rose before latency while CPU had capacity.       │
│ Suggested action: capture a 30-second trace.                   │
└────────────────────────────────────────────────────────────────┘
```

## Installation

### Build from source

```bash
dotnet build
dotnet test
```

### Install as global tool

```bash
dotnet pack src/DotPulse.Cli/DotPulse.Cli.csproj -o ./artifacts
dotnet tool install --global --add-source ./artifacts DotPulse.Tool
```

## Commands

### List processes

```bash
dotpulse ps
dotpulse ps --json
```

### Watch a process

```bash
dotpulse watch --pid 18420
dotpulse watch --process DotPulse.SampleApi
dotpulse watch --process Payments.Api --interval 2s --window 120s
dotpulse watch --pid 18420 --config dotpulse.json
dotpulse watch --pid 18420 --plain          # for CI/logs
dotpulse watch --pid 18420 --output session.dotpulse
```

### Record a session

```bash
dotpulse record --process DotPulse.SampleApi --duration 5m
dotpulse record --pid 18420 --duration 30s --output sample.dotpulse
```

### Replay a recording

```bash
dotpulse replay incident.dotpulse
dotpulse replay incident.dotpulse --speed 2
dotpulse replay incident.dotpulse --from 1m --to 3m
dotpulse replay incident.dotpulse --pause
```

### Compare recordings

```bash
dotpulse compare baseline.dotpulse incident.dotpulse
dotpulse compare baseline.dotpulse incident.dotpulse --json
```

### Export

```bash
dotpulse export incident.dotpulse --format json
dotpulse export incident.dotpulse --format csv
dotpulse export incident.dotpulse --format markdown
```

## Keyboard controls

While watching or replaying:

| Key | Action |
|-----|--------|
| `q` | Quit |
| `p` | Pause / resume |
| `r` | Start / stop recording |
| `d` | Toggle diagnostics |
| `1` | Overview |
| `2` | GC details |
| `3` | ThreadPool details |
| `4` | Diagnostics panel |
| `?` | Help |

## Diagnostic rules

| Code | Rule | Severity |
|------|------|----------|
| DOTPULSE001 | ThreadPool starvation | Warning |
| DOTPULSE002 | Allocation pressure | Warning |
| DOTPULSE003 | Possible memory retention | Warning |
| DOTPULSE004 | Exception storm | Warning/Critical |
| DOTPULSE005 | GC pressure | Warning |
| DOTPULSE006 | Lock contention | Warning |
| DOTPULSE007 | Idle process | Information |
| DOTPULSE008 | Process memory growth | Warning |

Every finding includes metric evidence, an explanation, and suggested investigation actions.

See [docs/diagnostic-rules.md](docs/diagnostic-rules.md) for details.

## Configuration

Provide a JSON configuration file:

```bash
dotpulse watch --pid 18420 --config dotpulse.json
```

See `dotpulse.json` in the repository root for defaults.

## Sample API demo

Start the sample API:

```bash
dotnet run --project samples/DotPulse.SampleApi
```

In another terminal, monitor it:

```bash
dotnet run --project src/DotPulse.Cli -- watch --process DotPulse.SampleApi
```

Trigger diagnostic conditions:

```bash
curl http://localhost:5000/healthy      # lightweight work
curl http://localhost:5000/cpu          # CPU load
curl http://localhost:5000/allocate     # heavy allocations
curl http://localhost:5000/exceptions   # exception storm
curl http://localhost:5000/blocking     # ThreadPool blocking
curl http://localhost:5000/contention   # lock contention
curl http://localhost:5000/retention    # memory retention
curl -X POST http://localhost:5000/reset  # reset demo state
```

Record and replay:

```bash
dotnet run --project src/DotPulse.Cli -- record \
  --process DotPulse.SampleApi --duration 30s --output sample.dotpulse

dotnet run --project src/DotPulse.Cli -- replay sample.dotpulse
```

## Architecture

See [docs/architecture.md](docs/architecture.md).

## Limitations

- Local process attachment only (no remote monitoring)
- EventPipe counter availability varies by .NET version
- Some counters (e.g. `% time in GC`) may not be available on all runtimes
- Process discovery uses heuristics; not all .NET processes may be detected
- Terminal dashboard requires ANSI-capable terminal for full graphics

## Security and permissions

- Attaching to processes owned by other users requires elevated privileges
- On macOS/Linux, tracing may require `sudo` for non-owned processes
- Recordings contain metric data only; no secrets or memory dumps

## Development

```bash
dotnet build
dotnet test
dotnet run --project samples/DotPulse.SampleApi
dotnet run --project src/DotPulse.Cli -- ps
dotnet run --project src/DotPulse.Cli -- watch --process DotPulse.SampleApi
```
