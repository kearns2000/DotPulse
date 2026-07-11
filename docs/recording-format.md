# Recording Format

DotPulse recordings use a versioned JSON Lines (`.dotpulse`) format for streaming writes without holding the entire session in memory.

## Format version

Current version: **1**

Readers reject files with `formatVersion > 1` with a clear error message.

## File structure

Each line is a self-contained JSON object with a `recordType` discriminator.

### Metadata record (first line)

```json
{
  "recordType": "metadata",
  "formatVersion": 1,
  "createdAt": "2026-07-11T14:35:00Z",
  "process": {
    "processId": 18420,
    "processName": "Payments.Api",
    "mainAssembly": "/path/to/Payments.Api.dll",
    "runtimeVersion": ".NET 9"
  },
  "sampleIntervalMilliseconds": 1000
}
```

### Sample record

```json
{
  "recordType": "sample",
  "timestamp": "2026-07-11T14:35:01Z",
  "metric": "CpuUsage",
  "value": 74.2,
  "unit": "%"
}
```

### Diagnostic record

```json
{
  "recordType": "diagnostic",
  "timestamp": "2026-07-11T14:35:20Z",
  "code": "DOTPULSE001",
  "severity": "Warning",
  "summary": "Probable ThreadPool starvation"
}
```

## Forward compatibility

- Unknown properties in any record are ignored
- Unknown `recordType` values are skipped
- Malformed JSON lines produce useful error messages with line context

## Default output naming

When `--output` is not specified for `record`:

```
{process-name-lowercase}-{yyyy-MM-dd-HHmmss}.dotpulse
```

Example: `dotpulse.sampleapi-2026-07-11-143500.dotpulse`

## Buffered I/O

Writers use buffered asynchronous file I/O with periodic flush. On cancellation (Ctrl+C), writers flush and close cleanly.

## Export formats

Recordings can be exported to:

- **json** — metadata + all samples as JSON
- **csv** — timestamp, metric, value, unit columns
- **markdown** — summary table (first 100 rows)
