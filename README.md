# CerbiStream — Logging governance for .NET

[![cerbi.io](https://img.shields.io/badge/cerbi.io-Visit%20Website-blue?style=for-the-badge)](https://cerbi.io)
[![NuGet](https://img.shields.io/nuget/v/CerbiStream?style=for-the-badge&color=green)](https://www.nuget.org/packages/CerbiStream)
[![Downloads](https://img.shields.io/nuget/dt/CerbiStream?style=for-the-badge)](https://www.nuget.org/packages/CerbiStream)
[![CerbiSuite](https://img.shields.io/badge/CerbiSuite-Compatible-brightgreen?style=for-the-badge)](https://cerbi.io)

CerbiStream sits on top of `Microsoft.Extensions.Logging` and enforces policy **before** logs leave your process: validate structured payloads, redact forbidden fields, and tag violations. It does not replace Serilog, NLog, or OpenTelemetry — it governs what those stacks receive.

## Quickstart (ASP.NET Core / generic host)

```bash
dotnet add package CerbiStream
```

```csharp
using CerbiStream.Configuration;

var builder = WebApplication.CreateBuilder(args); // or Host.CreateApplicationBuilder(args)

builder.Logging.AddCerbiStream();

var app = builder.Build();
var logger = app.Logger;
logger.LogInformation("User signup {email} {ssn}", "a@b.com", "111-11-1111");
app.Run();
```

Console apps need the generic host package in addition to CerbiStream:

```bash
dotnet add package Microsoft.Extensions.Hosting
```

What that one line does:

- Enables developer-mode governance with a default `cerbi_governance.json` (created under the app base directory if missing)
- **Wraps every registered `ILoggerProvider`** (Host defaults, `AddConsole`, Seq, App Insights, file fallback, custom sinks) so output keeps flowing and is redacted — see [CHANGELOG](CHANGELOG.md) / [MIGRATION-3.0](docs/MIGRATION-3.0.md)
- Does **not** clear your providers or open Service Bus / other network connections unless you configure a real queue
- **Lean core:** no AWS/Azure/GCP/RabbitMQ/Datadog/App Insights/OpenTelemetry/SqlClient PackageReferences — add those via optional packages

Intentionally ungoverned sink:

```csharp
builder.Logging.AddCerbiStream(o => o.WithUngovernedProvider<ConsoleLoggerProvider>());
```

### Optional destinations (3.0.0+)

```bash
dotnet add package CerbiStream.Aws                 # SQS, Kinesis, S3, CloudWatch
dotnet add package CerbiStream.Azure               # Service Bus, Queues, Blobs, scoring
dotnet add package CerbiStream.Gcp                 # Pub/Sub, GCS, Stackdriver
dotnet add package CerbiStream.RabbitMQ
dotnet add package CerbiStream.Datadog
dotnet add package CerbiStream.ApplicationInsights
dotnet add package CerbiStream.OpenTelemetry
dotnet add package CerbiStream.SqlServer
# or everything:
dotnet add package CerbiStream.All
```

Decision record: [docs/DEPENDENCY-SPLIT.md](docs/DEPENDENCY-SPLIT.md). Migration: [docs/MIGRATION-3.0.md](docs/MIGRATION-3.0.md).

Example console output shape:

```text
User signup a@b.com ***REDACTED***
```

Default forbidden fields: `password`, `ssn`, `creditCard`, `secret`, `token`, `apiKey`.  
`email` is **not** redacted by the default profile (add it to your policy if you need that).

## Presets

```csharp
builder.Logging.AddCerbiStream();                              // development (default)
builder.Logging.AddCerbiStream(o => o.ForProduction());        // governance on, console off — wire sinks
builder.Logging.AddCerbiStream(o => o.ForTesting());           // governance on, no queue
builder.Logging.AddCerbiStream(o => o.ForPerformance());       // no console / governance / queue (benchmark floor)
```

### Production sinks

Register sinks normally — `AddCerbiStream` wraps them:

```csharp
builder.Logging.AddConsole();
// builder.Logging.AddSerilog(...);
builder.Logging.AddCerbiStream(o => o
    .ForProduction()
    .WithGovernanceProfile("myservice"));
```

Lower-level helper that still uses an explicit inner factory: `AddCerbiGovernanceRuntime(innerFactory, profileName, configPath?)`.

## Configuration

| Mode | Code | Env |
|------|------|-----|
| Development | `EnableDeveloperMode()` (default) | `CERBISTREAM_MODE=development` |
| Production | `ForProduction()` | `CERBISTREAM_MODE=production` |
| Testing | `ForTesting()` | `CERBISTREAM_MODE=testing` |
| Performance | `ForPerformance()` | `CERBISTREAM_MODE=performance` |

Useful variables: `CERBISTREAM_GOVERNANCE_ENABLED`, `CERBISTREAM_GOVERNANCE_PROFILE`, `CERBI_GOVERNANCE_PATH`, `CERBISTREAM_CONSOLE_OUTPUT`, `CERBISTREAM_QUEUE_*`.

```csharp
builder.Logging.AddCerbiStream(o => o
    .FromEnvironment()
    .WithGovernanceProfile("override"));
```

## Governance policy

Auto-generated `cerbi_governance.json` uses the canonical Dashboard Profile format accepted by `Cerbi.Governance.Runtime`:

```json
{
  "name": "default",
  "appName": "CerbiStream",
  "version": "1.0.0",
  "status": "Published",
  "allowRelax": false,
  "disallowedFields": ["password", "ssn", "creditCard", "secret", "token", "apiKey"],
  "fieldSeverities": {
    "password": "Forbidden",
    "ssn": "Forbidden",
    "creditCard": "Forbidden",
    "secret": "Forbidden",
    "token": "Forbidden",
    "apiKey": "Forbidden"
  }
}
```

Legacy `LoggingProfiles` wrappers still load when you select a profile name and do **not** also put canonical Profile members (`Version`, `Name`, …) on the document root. Mixing those shapes fails to load; failures are fail-safe (stderr/trace diagnostic, original event forwarded, never thrown from `ILogger.Log*`).

## Performance (measured)

Earlier “parity / zero overhead” marketing came from suites that used a **disabled no-op** logging provider. Ignore those numbers.

Current evidence lives in-repo: [`RealSinkBenchmarks/BENCHMARKS.md`](RealSinkBenchmarks/BENCHMARKS.md) (BenchmarkDotNet, real console sinks writing to `TextWriter.Null`, Linux, .NET 9, one `LogInformation` with two structured properties).

| Method | Mean | Allocated |
|--------|------|-----------|
| MEL console | ~825 ns | 312 B |
| Serilog console | ~887 ns | 1432 B |
| NLog console | ~479 ns | 416 B |
| CerbiStream DevMinimal (plain adapter) | ~768 ns | 335 B |
| CerbiStream `ForPerformance` (no console/gov/queue) | ~66 ns | 88 B |

Caveats: DevMinimal is a `[Dev]` console adapter, not NLog’s layout engine. Governance wrapping (validate/redact) costs more than the plain adapter and is measured separately when you enable it. `ForPerformance` is a no-output floor, not a production configuration.

Reproduce:

```bash
dotnet run -c Release --project RealSinkBenchmarks -- --filter '*S1*' --join
```

## Demo

Working sample API (separate repo): https://github.com/Zeroshi/Cerbistream.Governance.Demo.API

## Encryption (post-quantum ready)

Opt-in payload encryption. Recommended mode is **AES-256-GCM** with a versioned envelope (legacy AES-128-CBC still decrypts). For hybrid key encapsulation that supports NIST FIPS 203/204 algorithms (ML-KEM, ML-DSA), add `CerbiStream.PostQuantum`.

```csharp
using CerbiStream.Helpers;

var key = EncryptionHelpers.GenerateRandomKey256();
builder.Logging.AddCerbiStream(o => o
    .WithAes256GcmEncryption()
    .WithEncryptionKey(key));
```

```bash
dotnet add package CerbiStream.PostQuantum
```

See [docs/POST-QUANTUM.md](docs/POST-QUANTUM.md) and [docs/CRYPTO-AUDIT.md](docs/CRYPTO-AUDIT.md). Wording: this library is **post-quantum ready** / supports NIST FIPS 203/204 algorithms where the OS provides them — not “quantum-proof”, “unbreakable”, or certified.

## Documentation

- [Quickstart](docs/QUICKSTART.md)
- [Installation](docs/INSTALLATION.md)
- [Migration 3.0](docs/MIGRATION-3.0.md)
- [Post-quantum ready crypto](docs/POST-QUANTUM.md)
- [Crypto audit](docs/CRYPTO-AUDIT.md)
- [Dependency split (ADR)](docs/DEPENDENCY-SPLIT.md)
- [Production checklist](docs/README-PRODUCTION.md)
- [Structured redaction contract](docs/structured-redaction-contract.md)
- [Troubleshooting](docs/TROUBLESHOOTING.md)
- [Changelog](CHANGELOG.md)

## FAQ

**Does this replace Serilog or NLog?** No — register them as usual; `AddCerbiStream` wraps their MEL providers (or use `AddCerbiGovernanceRuntime` for an explicit inner factory).

**Can governance be disabled?** Yes — `WithGovernanceChecks(false)` or `EnableDevModeMinimal()` behaves like a plain adapter.

**Will it call the network by default?** No. Scoring/Service Bus starts only when queue sending is enabled **and** `QueueHost` looks like `Endpoint=sb://...`.

## License

MIT
