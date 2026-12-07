# RealSinkBenchmarks

BenchmarkDotNet suite that measures CerbiStream against MEL, Serilog, NLog, and log4net using **real sinks**.

This is intentionally separate from the external `CerbiStream.BenchmarkTests` repo, which replaces every logger with a disabled no-op provider and is not a valid throughput measurement.

## Run

```bash
dotnet run -c Release --project RealSinkBenchmarks -- --filter *S1_*
```

Console sinks write to `TextWriter.Null` (no terminal I/O). File sinks write under `/tmp/cerbi-realsink-bench-files`.

## Scenarios

| Category | What it measures |
|----------|------------------|
| `1-Console` | One info log with two structured properties to a console-style sink |
| `1b-LeanProd` | `ForPerformance()` — no console, no governance, no queue (pipeline baseline) |
| `2-File` | Same message shape to file sinks |
| `3-Governance` | Cerbi governance runtime wrapping Serilog/MEL sinks |

## Smoke verify

```bash
dotnet run -c Release --project RealSinkBenchmarks -- verify
```
