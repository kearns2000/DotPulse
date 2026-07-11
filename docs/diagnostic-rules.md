# Diagnostic Rules

All rules implement `IDiagnosticRule` and return a `DiagnosticFinding` with evidence, explanation, and suggested actions. Rules are configurable via `dotpulse.json`.

## DOTPULSE001 — ThreadPool Starvation

**Severity:** Warning

**Triggers when:**
- ThreadPool queue length exceeds threshold for minimum duration
- CPU usage remains below saturation threshold
- Queue is elevated while completed work is not keeping pace

**Evidence:** queue length, CPU usage, thread count, completed work rate

**Suggested actions:** capture trace, inspect blocking calls, check sync-over-async, check connection pools

## DOTPULSE002 — Allocation Pressure

**Severity:** Warning

**Triggers when:**
- Allocation rate exceeds threshold relative to recent history
- Gen 0 collections are frequent and/or Gen 2 collections are rising

**Evidence:** allocation rate, Gen 0/Gen 2 collection rates, CPU usage

## DOTPULSE003 — Possible Memory Retention

**Severity:** Warning

**Triggers when:**
- GC heap grows across multiple collection cycles without returning to baseline
- Gen 2 collections occur but heap does not recover

Uses cautious wording — "possible retention" not "definite leak".

## DOTPULSE004 — Exception Storm

**Severity:** Warning or Critical

**Triggers when:**
- Exception rate exceeds configurable threshold
- Exception rate increases sharply vs previous window

Critical severity when rate exceeds 2× threshold.

## DOTPULSE005 — GC Pressure

**Severity:** Warning

**Triggers when:**
- Frequent Gen 2 collections and/or high percentage of time in GC
- Sustained allocation rate alongside GC activity

## DOTPULSE006 — Lock Contention

**Severity:** Warning

**Triggers when:**
- Monitor lock contention rate rises above threshold
- CPU is not saturated (contention, not compute-bound work)

## DOTPULSE007 — Idle Process

**Severity:** Information

**Triggers when:**
- CPU near zero, allocation rate near zero, queue length zero

This is informational — the process has minimal activity.

## DOTPULSE008 — Process Memory Growth

**Severity:** Warning

**Triggers when:**
- Working set grows consistently above configurable rate
- GC heap may also be rising

## Configuration

```json
{
  "diagnostics": {
    "threadPoolStarvation": {
      "enabled": true,
      "queueLengthThreshold": 100,
      "minimumDurationSeconds": 15,
      "maximumCpuPercent": 75
    }
  }
}
```

Each rule can be disabled individually. Sensible defaults apply when no configuration is supplied.
