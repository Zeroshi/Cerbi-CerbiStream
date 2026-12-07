using System.Threading;
using CerbiStream.Classes.OpenTelemetry;

namespace CerbiStream.OpenTelemetry;

/// <summary>Registers OpenTelemetry providers with CerbiStream core.</summary>
public static class CerbiStreamOpenTelemetry
{
    private static int _registered;

    /// <summary>Idempotent registration of OpenTelemetry providers.</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1) return;
        TelemetryProviderFactory.TryRegister("opentelemetry", static () => new OpenTelemetryProvider());
        TelemetryProviderFactory.TryRegister("optimizedopentelemetry", static () => new OptimizedTelemetryProvider());
    }
}
