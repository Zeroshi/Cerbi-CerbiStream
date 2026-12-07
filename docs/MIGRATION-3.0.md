# Migrating to CerbiStream 3.0.0

## Why 3.0.0?

Unreleased 2.1.0 added governance wrap-all. **3.0.0** keeps that behavior and **splits cloud/vendor destinations out of the core package**. Removing those PackageReferences and moving public destination types into add-on assemblies is a breaking change for apps that referenced AWS/Azure/GCP helpers from `CerbiStream.dll`, so the major version is honest.

## Choose your install

### Governed console / file only (lean)

```bash
dotnet add package CerbiStream
```

No AWSSDK, Azure.Storage/Messaging, Google.Cloud, RabbitMQ, Datadog, Application Insights, OpenTelemetry SDK, or SqlClient.

### Need the previous full surface (drop-in)

```bash
dotnet add package CerbiStream.All
```

Pulls core + every official add-on at the same version.

### Pick destinations à la carte

```bash
dotnet add package CerbiStream
dotnet add package CerbiStream.Aws              # SQS, Kinesis, S3, CloudWatch
dotnet add package CerbiStream.Azure            # Service Bus, Queues, Blobs, scoring
dotnet add package CerbiStream.Gcp              # Pub/Sub, GCS, Stackdriver
dotnet add package CerbiStream.RabbitMQ
dotnet add package CerbiStream.Datadog
dotnet add package CerbiStream.ApplicationInsights
dotnet add package CerbiStream.OpenTelemetry
dotnet add package CerbiStream.SqlServer
```

## API changes

| Before (2.0.x) | After (3.0.0) |
|----------------|---------------|
| `new CerbiLoggerBuilder().UseAwsSqs(...)` in core | Same call after referencing `CerbiStream.Aws` (`using CerbiStream.Aws;`) |
| `UseAzureServiceBus` / `UseBlobStorage` | `CerbiStream.Azure` extensions |
| `UseGooglePubSub` / `UseGcs` | `CerbiStream.Gcp` extensions |
| `UseRabbitMQ` | `CerbiStream.RabbitMQ` extensions |
| `TelemetryProviderFactory.Create("appinsights")` | Works when `CerbiStream.ApplicationInsights` is referenced |
| `new ScoringService(...)` | `CerbiStream.Azure.Scoring.ScoringService` (or let `AddCerbiStream` create it when Azure is referenced + SB configured) |
| Governance wrap-all | Unchanged from the 2.1.0 design — still wraps every `ILoggerProvider` |

Legacy marker: obsolete type `CerbiStream.Configuration.CerbiLoggerBuilderCloudLegacy` lists add-on package ids.

## Governance

`AddCerbiStream()` still wraps every registered provider. Add-on queue senders plug in through `CerbiLoggerBuilder` extensions / `WithQueueSender` and stay under the same governance path when you use MEL + `AddCerbiStream`.
