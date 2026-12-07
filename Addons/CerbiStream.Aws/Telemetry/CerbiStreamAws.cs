using System.Threading;
using CerbiStream.Classes.OpenTelemetry;

namespace CerbiStream.Aws;

/// <summary>Registers AWS CloudWatch telemetry with CerbiStream core.</summary>
public static class CerbiStreamAws
{
    private static int _registered;

    /// <summary>Idempotent registration of the AWS CloudWatch telemetry provider.</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1) return;
        TelemetryProviderFactory.TryRegister("awscloudwatch", static () => new AWSCloudWatchTelemetryProvider());
    }
}
