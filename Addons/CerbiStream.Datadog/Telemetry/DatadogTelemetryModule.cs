using System.Runtime.CompilerServices;

namespace CerbiStream.Datadog;

internal static class DatadogTelemetryModule
{
    [ModuleInitializer]
    internal static void Initialize() => CerbiStreamDatadog.Register();
}
