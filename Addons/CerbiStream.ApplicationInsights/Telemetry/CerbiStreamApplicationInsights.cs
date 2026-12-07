using System.Threading;
using CerbiStream.Classes.OpenTelemetry;

namespace CerbiStream.ApplicationInsights;

/// <summary>Registers Application Insights telemetry with CerbiStream core.</summary>
public static class CerbiStreamApplicationInsights
{
    private static int _registered;

    /// <summary>Idempotent registration of the Application Insights telemetry provider.</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1) return;
        TelemetryProviderFactory.TryRegister("appinsights", static () => new AppInsightsTelemetryProvider());
    }
}
