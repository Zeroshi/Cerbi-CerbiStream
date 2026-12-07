# Installation and Setup

Supported frameworks: **.NET 8, .NET 9, and .NET 10**.

## 1) Install the package

```bash
dotnet add package CerbiStream
```

Console apps that use `Host.CreateApplicationBuilder` also need:

```bash
dotnet add package Microsoft.Extensions.Hosting
```

`Cerbi.Governance.Runtime` is already a dependency of CerbiStream; you do not need to add it separately for the default path.

Optional destination packages (same version as core), or one metapackage:

```bash
dotnet add package CerbiStream.All
# or: CerbiStream.Aws / .Azure / .Gcp / .RabbitMQ / .Datadog /
#     .ApplicationInsights / .OpenTelemetry / .SqlServer
```

See [MIGRATION-3.0.md](MIGRATION-3.0.md) and [DEPENDENCY-SPLIT.md](DEPENDENCY-SPLIT.md).

If you are developing this repository, reference `LoggingStandards/CerbiStream.csproj` (and the add-on projects under `Addons/`) instead of the NuGet package.

## 2) One-line setup (recommended)

```csharp
using CerbiStream.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddCerbiStream();

var app = builder.Build();
var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("demo");

logger.LogInformation("{ssn} {userId}", "111-22-3333", "u1");
// Console shows: ***REDACTED*** u1

await app.RunAsync();
```

ASP.NET Core:

```csharp
using CerbiStream.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddCerbiStream();
var app = builder.Build();
app.Run();
```

`AddCerbiStream()` enables governance by default, creates `cerbi_governance.json` if missing, and **wraps every registered `ILoggerProvider`** so Host defaults and your sinks keep flowing while PII is redacted. Exclude a sink with `WithUngovernedProvider<T>()` — see [MIGRATION-3.0.md](MIGRATION-3.0.md).

## 3) Production sinks

Register sinks on the logging builder as usual:

```csharp
using CerbiStream.Configuration;

builder.Logging.AddConsole();
// builder.Logging.AddSerilog(...);
builder.Logging.AddCerbiStream(o => o
    .ForProduction()
    .WithGovernanceProfile("default"));
```

Lower-level API (clears host providers and writes only to an inner factory you supply):

```csharp
using Microsoft.Extensions.Logging;

var innerFactory = LoggerFactory.Create(b => b.AddConsole());
builder.Logging.AddCerbiGovernanceRuntime(innerFactory, profileName: "default");
```

## 4) Governance policy file

Create `cerbi_governance.json` next to the app, or set `CERBI_GOVERNANCE_PATH`.

Canonical Dashboard Profile format:

```json
{
  "name": "default",
  "appName": "my-service",
  "version": "1.0.0",
  "disallowedFields": ["ssn"],
  "fieldSeverities": { "ssn": "Forbidden", "creditCard": "Forbidden" }
}
```

Legacy `LoggingProfiles` wrappers remain supported when a profile name is supplied and the document root does not also include canonical Profile members such as `Version` or `Name`.

## 5) Production checklist (quick)

- Use a stable profile name (for example, `default` or your service name).
- Keep the policy file in a controlled location and validate changes in CI.
- Register real sinks on the logging builder (they are wrapped) or use `AddCerbiGovernanceRuntime` for an explicit inner factory.
- List PII fields in `disallowedFields` or mark them `Forbidden`.
- Configure Azure Service Bus scoring only with a real `Endpoint=sb://...` connection string; `localhost` does not open a connection.
