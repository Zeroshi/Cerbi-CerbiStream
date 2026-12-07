# Release Notes

Use this file to track changes between releases.

## 2.1.0 - 2026-12-07
- Behavior change: governed `AddCerbiStream` **wraps every registered `ILoggerProvider`** (does not clear siblings). Host defaults and user sinks keep flowing and are redacted. Version is **2.1.0** (not 2.0.8) so NuGet sorts above published `2.0.111`.
- Migration: keep `AddConsole` / Seq / App Insights / file as usual; use `WithUngovernedProvider<T>()` for an intentional ungoverned sink.
- `WithFileFallback` under governance is wrapped like any other provider (redacted).
- Multi-cloud PackageReferences unchanged in this release; see `docs/DEPENDENCY-SPLIT.md` for the proposed optional package split.
- Docs cite `RealSinkBenchmarks` only; removed unverified parity/zero-overhead claims from the README package readme.
- Package polish: icon, clearer description/tags, AWSSDK.S3 bump, drop unused Moq/NUnit from the library csproj.
- Obsolete guidance on overlapping preset methods (`EnableProductionMode`, `EnableBenchmarkMode`, developer telemetry presets, `AddDevLogging`).

## 2.0.7 - 2026-12-07
- Governance defaults / fail-safe logging / quiet unconfigured scoring (#71).
- Plain logging hot path + `RealSinkBenchmarks` (#74).

## 2.0.127 - 2026-10-20
- Prevent original-state formatters from reintroducing redacted structured fields into rendered messages. Standard templates retain positional formatting; changed custom states without a usable template render sanitized JSON.
- Only add disallowed-field violations for fields present in the record, preserving unrelated violations without equivalent duplicates.
- Add regressions for rendered output, repeated placeholders, clean records, and exception/debugging context. See `structured-redaction-contract.md` for the supported input domain and exclusions.

## 2.0.5 - 2026-06-24
- **Security: Fix OpenTelemetry CVE chain (issues #28-32)** — Resolved NU1605 package downgrade errors caused by OpenTelemetry 1.15.3 pulling in `Microsoft.Extensions.Logging.Configuration 10.0.0`, which requires `Microsoft.Extensions.Configuration.Abstractions >= 10.0.0` and `Microsoft.Extensions.Configuration >= 10.0.0`. Upgraded the following packages from 9.0.8 → 10.0.0:
  - `Microsoft.Extensions.Configuration`
  - `Microsoft.Extensions.Configuration.Abstractions`
  - `Microsoft.Extensions.Hosting.Abstractions`
- OpenTelemetry 1.15.3 and OpenTelemetry.Exporter.Console 1.15.3 are now fully compatible with no transitive dependency conflicts.

## 2.0.6 - 2026-07-11
- **Security: remediate CVE-2026-40894 (issue #32)** — Upgraded OpenTelemetry and OpenTelemetry.Exporter.Console from 1.15.3 to 1.16.0 so downstream resolution no longer pulls vulnerable OpenTelemetry.Api 1.13.0 transitively.

## 1.1.22 - 2026-01-01
- Security: Added an explicit dependency on `System.Text.Encodings.Web` 8.0.0 to remediate CVE-2021-26701 across downstream consumers.
