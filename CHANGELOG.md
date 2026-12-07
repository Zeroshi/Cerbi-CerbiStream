# Changelog
All notable changes to this project will be documented in this file.

The format is based on Keep a Changelog and this project adheres to Semantic Versioning.

## Unreleased
### Fixed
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
