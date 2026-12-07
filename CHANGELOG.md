# Changelog
All notable changes to this project will be documented in this file.

The format is based on Keep a Changelog and this project adheres to Semantic Versioning.

## [2.1.0] - 2026-12-07

### Changed (behavior)
- **Governance wraps every registered `ILoggerProvider`** when enabled via `AddCerbiStream`. Host/WebApplication defaults and user sinks (`AddConsole`, Seq, Application Insights, file fallback, custom providers) keep flowing and are redacted. Providers are **not** cleared.
- Providers registered before or after `AddCerbiStream` are included (wrapping happens when `ILoggerFactory` is built; late `ILoggerFactory.AddProvider` calls are wrapped too).
- **`WithFileFallback` under governance** is a normal DI provider and is wrapped like any other sink, so file output is redacted.

### Migration from ≤2.0.x
Previous guidance that told you to `ClearProviders` / put sinks only in `WithInnerFactoryProvider` is obsolete for `AddCerbiStream`.

1. **Keep registering sinks as usual** — they are governed automatically:
   ```csharp
   builder.Logging.AddConsole();
   builder.Logging.AddCerbiStream();
   // or AddCerbiStream first, then AddConsole — both are governed
   ```
2. **Intentionally ungoverned sink** — exclude by provider type:
   ```csharp
   builder.Logging.AddCerbiStream(o => o
       .EnableDeveloperMode()
       .WithUngovernedProvider<ConsoleLoggerProvider>());
   ```
3. **`AddCerbiGovernanceRuntime(innerFactory, …)`** still clears providers and writes only to the inner factory (explicit wrap API). Prefer `AddCerbiStream` for host apps.

NuGet already publishes versions such as `2.0.111`, so this release is **2.1.0** (not 2.0.8) to sort above the published line and to signal the governance wiring behavior change.

### Fixed
- Zero-config Host/WebApplication logging no longer leaks PII through the default console (providers are wrapped, not bypassed).
- File fallback no longer bypasses governance when checks are enabled.
- README / quickstart / installation docs no longer claim unverified “parity / zero overhead”; they cite `RealSinkBenchmarks` numbers and caveats.
- Example governance JSON updated to the canonical Dashboard Profile format.
- Package metadata: description, tags, title, icon, release notes pointer; removed unused Moq/NUnit package references from the library project; bumped AWSSDK.S3 to clear NU1603; aligned `System.Text.Encodings.Web` to 10.0.0 with Logging.Console.

### Changed
- Marked overlapping presets obsolete with guidance: `EnableProductionMode` → `ForProduction`, `EnableBenchmarkMode` → `ForPerformance`, `EnableDeveloperModeWith/WithoutTelemetry` → `EnableDeveloperMode` / `EnableDevModeMinimal`, `AddDevLogging` → `AddCerbiStream`.
- Added `WithUngovernedProvider<T>()` / `WithUngovernedProvider(Type)` for intentional ungoverned sinks.
- Obsolete `WithPreserveSiblingProviders` (clearing is no longer used).

### Dependencies
- Multi-cloud SDKs (AWS / Azure / GCP / Datadog / RabbitMQ) remain PackageReferences in the single `CerbiStream` package; they are still only constructed when those integrations are explicitly configured. A non-breaking optional split is proposed in [`docs/DEPENDENCY-SPLIT.md`](docs/DEPENDENCY-SPLIT.md) for a follow-up PR (not done here).

### Fixed (carried from 2.0.7 work)
- Auto-generated `cerbi_governance.json` now uses the canonical Dashboard Profile format accepted by `Cerbi.Governance.Runtime` (no mixed `Version` + `LoggingProfiles` root).
- Governance/profile failures fail safe inside `ILogger.Log*` instead of throwing to callers.
- Dev/minimal modes no longer start Azure Service Bus scoring or emit "dropping N events" noise when a queue is not configured.
- Docs/samples updated to the canonical profile format; MEL console rendered-message redaction documented (inner-factory path).
- Plain MEL adapter (`CerbiStreamLoggerAdapter`) no longer writes to the console when `EnableConsoleOutput` is false (the previous `else` branch always called `Console.WriteLine` with a `[QueueType]` prefix).
- Plain MEL adapter skips the formatter entirely when console output and scoring are both inactive (`ForPerformance` / lean prod-plain).
- `WithAsyncConsoleOutput(true)` now applies to the MEL adapter path (not only `Relax()` wrapper), chosen per adapter/provider so sync registrations stay synchronous.
- Async console dispatcher falls back to synchronous `WriteLine` when the bounded queue is full, and provider dispose completes/drains the channel before shutdown.
- Scoring transform hot path: remove per-call reflection for optional DTO fields; cache `DEPLOYMENT_ID`; avoid nullable-dictionary / enum `ToString` churn on the adapter scoring branch.

### Added
- In-repo `RealSinkBenchmarks` BenchmarkDotNet project that compares CerbiStream against MEL/Serilog/NLog/log4net using real sinks (not no-op providers).
- First-run / provider-wrapping governance unit tests (Host path, before/after AddConsole, custom provider, opt-out, no double-log, file fallback).

## [1.1.22] - 2026-01-01
### Security
- Added an explicit reference to `System.Text.Encodings.Web` 8.0.0 to ensure builds consume a version that addresses CVE-2021-26701.

## [1.1.20] -2025-10-30
### Changed
- Pinned build to .NET9 SDK via `global.json` (roll-forward latestFeature; allowPrerelease=true). Planned post-GA bump to `10.0.100`.
- Centralized C# `LangVersion=latest`, `Nullable=enable`, `Deterministic=true` in `Directory.Build.props`; enabled `TreatWarningsAsErrors` for packable projects in CI.
- Kept TFMs unchanged (`net8.0`). No runtime TFM change.
- Added simple benchmark scripts `scripts/bench.sh` and `scripts/bench.ps1`.

### Notes
- CI workflows updated to use `9.0.x` SDK; no other changes.
- No API changes. Patch version bump only.
