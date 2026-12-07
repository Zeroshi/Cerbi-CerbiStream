using System.Runtime.CompilerServices;

namespace CerbiStream.ApplicationInsights;

internal static class ApplicationInsightsTelemetryModule
{
    [ModuleInitializer]
    internal static void Initialize() => CerbiStreamApplicationInsights.Register();
}
