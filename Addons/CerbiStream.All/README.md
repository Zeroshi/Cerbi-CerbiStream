# CerbiStream.All

Metapackage pulling **CerbiStream** (lean core) plus every official add-on:

- CerbiStream.Aws
- CerbiStream.Azure
- CerbiStream.Gcp
- CerbiStream.RabbitMQ
- CerbiStream.Datadog
- CerbiStream.ApplicationInsights
- CerbiStream.OpenTelemetry
- CerbiStream.SqlServer
- CerbiStream.PostQuantum

```bash
dotnet add package CerbiStream.All
```

Prefer individual add-ons when you only need one cloud. See [docs/MIGRATION-3.0.md](https://github.com/Zeroshi/Cerbi-CerbiStream/blob/master/docs/MIGRATION-3.0.md).
