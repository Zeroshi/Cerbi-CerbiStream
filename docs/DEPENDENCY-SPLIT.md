# Decision record: CerbiStream package split (3.0.0)

**Status:** Accepted  
**Date:** 2026-12-07  
**Supersedes:** the 2.1.0 proposal sketch in this file

## Context

CerbiStream 2.0.x / unreleased 2.1.0 shipped as a single NuGet package that transitively pulled AWS, Azure, GCP, Datadog, RabbitMQ, Application Insights, OpenTelemetry, and SqlClient SDKs. Most apps that only need governed console/file logging never construct those types, but still paid the restore/graph cost.

## Decision

Ship a **lean `CerbiStream` core** plus **optional destination add-ons**, versioned together as **3.0.0**.

| Package | Contents |
|---------|----------|
| **CerbiStream** | MEL/governance wrap-all, console + file fallback, encryption, health, scoring contracts/`IScoringService`, env presets, `CerbiLoggerBuilder` core (`UseHttp` / `UseKafka` / `WithQueueSender`) |
| **CerbiStream.Aws** | SQS, Kinesis, S3, CloudWatch Logs telemetry |
| **CerbiStream.Azure** | Service Bus, Storage Queues, Blobs, Service Bus scoring shipper |
| **CerbiStream.Gcp** | Pub/Sub, Cloud Storage, Stackdriver logging |
| **CerbiStream.RabbitMQ** | RabbitMQ queue sender |
| **CerbiStream.Datadog** | Datadog.Trace telemetry provider |
| **CerbiStream.ApplicationInsights** | Application Insights telemetry (+ initializer) |
| **CerbiStream.OpenTelemetry** | OpenTelemetry + optimized OpenTelemetry providers |
| **CerbiStream.SqlServer** | SQL Server / Azure SQL `ISendMessage` destination |
| **CerbiStream.PostQuantum** | Opt-in hybrid ML-KEM key wrap + ML-DSA signing (3.1.0+); core keeps AES-256-GCM envelopes |
| **CerbiStream.All** | Metapackage: core + every official add-on |

### Grouping rationale

- **Application Insights** is separate from **Azure** messaging/storage — different SDK and audience (telemetry vs queues/blobs).
- **SqlServer** is separate from Azure — `System.Data.SqlClient` / DB destination, not Storage/Service Bus.
- **OpenTelemetry** is optional — many MEL-only apps do not want the OTel SDK graph.
- **RabbitMQ / Datadog** are single-vendor packages matching their SDKs.
- **PostQuantum** is separate from core so net8 consumers without PQ OS support are not forced into a specialized crypto surface; core still ships AES-256-GCM.
- Cloud **telemetry** registers with `TelemetryProviderFactory` via each add-on’s public `Register()` (also invoked automatically when `CreateTelemetryProvider` runs and the assembly is referenced).
- Azure **scoring** registers `ScoringServiceFactory.Create` the same way.

## Consequences

- Installing only `CerbiStream` no longer restores cloud SDKs (breaking for apps that referenced cloud helper types from `CerbiStream.dll`).
- Upgrade path from 2.0.x: install `CerbiStream.All`, or core + the specific add-ons you use. See [MIGRATION-3.0.md](MIGRATION-3.0.md).
- Governance wrap-all from unreleased 2.1.0 is included in 3.0.0.
- Release workflow packs and pushes every package at the same version.

## Non-goals

- This release does not publish to NuGet by itself (still gated on a GitHub release).
- Kafka remains a CLI stub in core (no Confluent package).
