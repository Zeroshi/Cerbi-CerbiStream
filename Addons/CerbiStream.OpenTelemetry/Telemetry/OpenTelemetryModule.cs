using System.Runtime.CompilerServices;

namespace CerbiStream.OpenTelemetry;

internal static class OpenTelemetryModule
{
    [ModuleInitializer]
    internal static void Initialize() => CerbiStreamOpenTelemetry.Register();
}
