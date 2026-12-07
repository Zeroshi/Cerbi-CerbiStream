# Real-sink benchmark results

Measured with BenchmarkDotNet 0.15.8 on Linux, .NET 9, one `LogInformation` with two structured properties. Console sinks write to `TextWriter.Null`.

## Evidence baseline (NuGet CerbiStream 2.0.6, 2026-12-07)

Shared 8-vCPU Xeon VM — values from the attached `cerbi-bench-evidence` run:

| Method | Mean | Allocated |
|--------|------|-----------|
| MEL console | 719 ns | 312 B |
| Serilog console | 734 ns | 1424 B |
| NLog console | 457 ns | 0 B |
| log4net console | 725 ns | 591 B |
| **CerbiStream DevMinimal sync** | **1692 ns** | **1704 B** |
| CerbiStream DevMinimal async | 1832 ns | 1704 B |

### Hot-path breakdown (why ~1704 B / ~1.7 µs)

Profiled against the shipping plain MEL adapter:

| Contributor | Approx. cost | Notes |
|-------------|--------------|-------|
| `ScoringEventTransformer.Transform` | ~1400 B / ~1.8 µs | Ran even in DevMinimal because `QueueHost` defaulted to `"localhost"` and `DisableQueueSending` was false until 2.0.x governance-defaults fix |
| `new Dictionary` + `Guid.NewGuid().ToString("N")` | ~200–500 B | Scoring enqueue payload |
| `$"[Dev] {level}: {message}"` + `Console.WriteLine` | ~112 B | Always executed; when `EnableConsoleOutput=false` the adapter still wrote `[QueueType] ...` |
| MEL `LogInformation` formatting | ~300 B | Shared with MEL baseline |

## After this PR (project reference / 2.0.7), same machine class

| Method | Mean | Allocated |
|--------|------|-----------|
| MEL console | 825 ns | 312 B |
| Serilog console | 887 ns | 1432 B |
| NLog console | 479 ns | 416 B |
| log4net console | 764 ns | — |
| **CerbiStream DevMinimal sync** | **768 ns** | **335 B** |
| CerbiStream DevMinimal async | 669 ns | — |
| CerbiStream lean plain console | 611 ns | 317 B |
| **CerbiStream ForPerformance (no console/gov/queue)** | **66 ns** | **88 B** |

Reproduce:

```bash
dotnet run -c Release --project RealSinkBenchmarks -- --filter '*S1*' --join
```

## Design vs fixable later

**Fixed here:** accidental scoring on minimal/dev, unconditional console write, eager formatter when nothing is enabled, async console not wired to the MEL adapter, scoring DTO reflection/`DEPLOYMENT_ID` per call.

**Inherent / later:**

- MEL `LogInformation(template, args)` allocates `FormattedLogValues` before any provider runs (~88 B floor).
- DevMinimal is a console adapter with a `[Dev]` prefix, not an optimized layout engine like NLog.
- Enabling real Azure Service Bus scoring still builds a `ScoringEventDto` graph (Guid, dictionaries, nested DTOs) — expected product cost.
- Governance runtime wrapping (scenario 3) still copies structured state and validates/redacts; that path was out of scope for the plain-logging fixes above.
