# Changelog
All notable changes to this project will be documented in this file.

The format is based on Keep a Changelog and this project adheres to Semantic Versioning.

## [3.1.0] - 2026-12-07

### Added
- **Post-quantum ready** cryptography (opt-in, crypto-agile):
  - Core: recommended **AES-256-GCM** payload encryption with versioned `CS2.` envelopes (`ce` / `kw` algorithm ids). Legacy AES-128-CBC outputs remain decryptable.
  - Add-on **`CerbiStream.PostQuantum`**: hybrid key encapsulation (ECDH-P256 or X25519 + **ML-KEM-768**, NIST FIPS 203) and optional **ML-DSA-65** (FIPS 204) signing/verify for tamper evidence.
  - Runtime feature detection (`MLKem.IsSupported` / `MLDsa.IsSupported`); classical fallback with clear diagnostics when PQ APIs are unavailable — logging does not fail solely because PQ is unsupported.
  - Docs: [docs/CRYPTO-AUDIT.md](docs/CRYPTO-AUDIT.md), [docs/POST-QUANTUM.md](docs/POST-QUANTUM.md).
- Measured per-log encrypt overhead test (`CryptoOverheadMeasurementTests`) for legacy CBC, AES-256-GCM, and hybrid wrap.

### Changed
- Package set version **3.1.0** (additive; 3.0.0 destination split unchanged).
- `CerbiStream.All` now also references `CerbiStream.PostQuantum`.

## [3.0.0] - 2026-12-07

### Breaking
- **CerbiStream is now a lean core package.** Cloud/vendor SDKs (AWS, Azure messaging/storage, GCP, RabbitMQ, Datadog, Application Insights, OpenTelemetry, SqlClient) moved to optional add-on packages. Apps that referenced those destination types from `CerbiStream.dll` must install the matching add-on or `CerbiStream.All`.
- `CerbiLoggerBuilder` cloud `Use*` methods moved to add-on extension methods (`CerbiStream.Aws`, `CerbiStream.Azure`, …). Core keeps `UseHttp`, `UseKafka`, and `WithQueueSender`.
- `ScoringService` implementation moved to `CerbiStream.Azure` (`CerbiStream.Azure.Scoring`). Core keeps `IScoringService`, options, and `ScoringServiceFactory`.
- `TelemetryProviderFactory` no longer hard-codes vendor types; add-ons register via `Register()` / public bootstrap types.
- Version jumps to **3.0.0** (unreleased 2.1.0 wrap-all work is included). See [docs/MIGRATION-3.0.md](docs/MIGRATION-3.0.md).

### Added
- Packages: `CerbiStream.Aws`, `CerbiStream.Azure`, `CerbiStream.Gcp`, `CerbiStream.RabbitMQ`, `CerbiStream.Datadog`, `CerbiStream.ApplicationInsights`, `CerbiStream.OpenTelemetry`, `CerbiStream.SqlServer`, `CerbiStream.All`.
- Decision record: [docs/DEPENDENCY-SPLIT.md](docs/DEPENDENCY-SPLIT.md).
- Core dependency-closure tests and add-on builder smoke tests.

### Changed (behavior, from unreleased 2.1.0)
- **Governance wraps every registered `ILoggerProvider`** when enabled via `AddCerbiStream`. Host/WebApplication defaults and user sinks keep flowing and are redacted. Providers are **not** cleared.
- Providers registered before or after `AddCerbiStream` are included.
- **`WithFileFallback` under governance** is a normal DI provider and is wrapped like any other sink.

### Migration from ≤2.0.x
1. For lean logging: `dotnet add package CerbiStream`.
2. For previous full dependency surface: `dotnet add package CerbiStream.All`.
3. Or add only the destination packages you need (see [MIGRATION-3.0.md](docs/MIGRATION-3.0.md)).
4. Keep registering MEL sinks as usual — they are governed automatically.
5. Intentionally ungoverned sink: `WithUngovernedProvider<TProvider>()`.

### Fixed (carried from 2.0.7 / 2.1.0 work)
- Zero-config Host/WebApplication logging no longer leaks PII through the default console.
- File fallback no longer bypasses governance when checks are enabled.
- Docs cite `RealSinkBenchmarks` numbers; removed unverified parity claims.
- Package metadata polish (description, tags, icon).

### Measured (core package)
| Metric | Before (fat 2.1.0 pack) | After (3.0.0 core) |
|--------|-------------------------|--------------------|
| `.nupkg` size | 327,146 bytes | 290,014 bytes |
| Direct PackageReferences | 35 | 16 |
| Transitive closure (net8.0) | 90 | 39 |
| Cloud/vendor packages in closure | 29 | 0 |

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
