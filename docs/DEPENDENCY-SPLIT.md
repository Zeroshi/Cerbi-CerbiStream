# Proposed CerbiStream package split (not in 2.1.0)

CerbiStream 2.1.0 still ships one NuGet package that transitively pulls AWS, Azure, GCP, Datadog, RabbitMQ, and related SDKs. Those types are only constructed when callers explicitly select the matching queue/telemetry/storage path (for example `UseAzureServiceBus`, `TelemetryProviderFactory`, scoring with a real `Endpoint=sb://...` connection string). Default `AddCerbiStream()` does not open cloud network connections.

Removing those `PackageReference`s from the core project in this release would be a **breaking** compile-time change for consumers who reference cloud helper types from `CerbiStream.dll`.

## Proposed follow-up packages

| Package | Contents |
|---------|----------|
| **CerbiStream** (core) | MEL/governance wiring, console + file fallback, encryption, health, scoring contracts, env presets |
| **CerbiStream.Azure** | Service Bus, Storage Queues, Blobs, App Insights helpers |
| **CerbiStream.Aws** | SQS, Kinesis, S3, CloudWatch Logs telemetry |
| **CerbiStream.Gcp** | Pub/Sub, Cloud Storage, Stackdriver logging |
| **CerbiStream.Datadog** | Datadog.Trace telemetry provider |
| **CerbiStream.RabbitMq** | RabbitMQ queue sender |

Core would keep interfaces (`ISendMessage`, `ITelemetryProvider`, etc.) and factories that load optional packages via documented package references (or type-forwarding), so existing extension method names can move without forcing every app to restore every cloud SDK.

## Safe steps already true in 2.1.0

- Scoring / Service Bus clients are created only when a real Service Bus connection string is configured.
- Cloud telemetry/queue classes are not constructed by zero-config developer mode.
- README and changelog document that the heavy graph remains until a dedicated split PR.
