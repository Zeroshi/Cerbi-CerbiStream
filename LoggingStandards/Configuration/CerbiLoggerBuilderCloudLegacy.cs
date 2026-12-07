using System;

namespace CerbiStream.Configuration;

/// <summary>
/// Marker for cloud <c>CerbiLoggerBuilder.Use*</c> APIs removed from the lean CerbiStream core in 3.0.0.
/// Install the matching add-on (or <c>CerbiStream.All</c>) and call the extension methods there.
/// </summary>
[Obsolete("Cloud CerbiLoggerBuilder.Use* methods moved to CerbiStream.* add-on packages. See docs/MIGRATION-3.0.md. Use CerbiStream.All to restore the previous full surface.")]
public static class CerbiLoggerBuilderCloudLegacy
{
    /// <summary>Package id for AWS destinations (SQS, Kinesis, S3, CloudWatch).</summary>
    public const string AwsPackage = "CerbiStream.Aws";

    /// <summary>Package id for Azure destinations (Service Bus, Queues, Blobs, scoring).</summary>
    public const string AzurePackage = "CerbiStream.Azure";

    /// <summary>Package id for GCP destinations (Pub/Sub, GCS, Stackdriver).</summary>
    public const string GcpPackage = "CerbiStream.Gcp";

    /// <summary>Package id for RabbitMQ.</summary>
    public const string RabbitMqPackage = "CerbiStream.RabbitMQ";

    /// <summary>Package id for Datadog telemetry.</summary>
    public const string DatadogPackage = "CerbiStream.Datadog";

    /// <summary>Package id for Application Insights telemetry.</summary>
    public const string ApplicationInsightsPackage = "CerbiStream.ApplicationInsights";

    /// <summary>Package id for OpenTelemetry providers.</summary>
    public const string OpenTelemetryPackage = "CerbiStream.OpenTelemetry";

    /// <summary>Package id for SQL Server destinations.</summary>
    public const string SqlServerPackage = "CerbiStream.SqlServer";

    /// <summary>Metapackage that references core plus every official add-on.</summary>
    public const string AllPackage = "CerbiStream.All";
}
