# Release Notes

Use this file to track changes between releases.

## 3.1.0 - 2026-12-07
- **Post-quantum ready** (opt-in): AES-256-GCM + versioned envelopes in core; `CerbiStream.PostQuantum` hybrid ML-KEM-768 wrap and ML-DSA-65 signing. See `docs/POST-QUANTUM.md` and `docs/CRYPTO-AUDIT.md`.
- Runtime PQ feature detection with classical fallback; never fails logging solely because ML-KEM/ML-DSA OS support is missing.
- Package version 3.1.0; `CerbiStream.All` includes PostQuantum.

## 3.0.0 - 2026-12-07
- **Package split:** lean `CerbiStream` core + optional add-ons (`Aws`, `Azure`, `Gcp`, `RabbitMQ`, `Datadog`, `ApplicationInsights`, `OpenTelemetry`, `SqlServer`) and `CerbiStream.All` metapackage. See `docs/DEPENDENCY-SPLIT.md` and `docs/MIGRATION-3.0.md`.
- Includes unreleased 2.1.0 wrap-all behavior: governed `AddCerbiStream` wraps every `ILoggerProvider` (does not clear siblings).
- Release workflow packs/pushes every package at the same version; CI packs and validates core has no cloud SDK deps.
- Measured core shrink: direct deps 35→16, transitive closure 90→39, cloud/vendor packages in closure 29→0.

## 2.1.0 - 2026-12-07 (unreleased; folded into 3.0.0)
- Behavior change: governed `AddCerbiStream` **wraps every registered `ILoggerProvider`** (does not clear siblings).
- Migration notes for wrap-all; file fallback under governance; docs/benchmarks polish.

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
