using System.Threading;
using CerbiStream.Classes.OpenTelemetry;

namespace CerbiStream.Gcp;

/// <summary>Registers GCP Stackdriver telemetry with CerbiStream core.</summary>
public static class CerbiStreamGcp
{
    private static int _registered;

    /// <summary>Idempotent registration of the GCP Stackdriver telemetry provider.</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1) return;
        TelemetryProviderFactory.TryRegister("gcpstackdriver", static () => new GCPStackdriverTelemetryProvider());
    }
}
