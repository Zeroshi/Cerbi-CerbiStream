using System.Threading;
using CerbiStream.Classes.OpenTelemetry;

namespace CerbiStream.Datadog;

/// <summary>Registers Datadog telemetry with CerbiStream core.</summary>
public static class CerbiStreamDatadog
{
    private static int _registered;

    /// <summary>Idempotent registration of the Datadog telemetry provider.</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1) return;
        TelemetryProviderFactory.TryRegister("datadog", static () => new DatadogTelemetryProvider());
    }
}
