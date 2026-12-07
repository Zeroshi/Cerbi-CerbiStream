using System.Runtime.CompilerServices;

namespace CerbiStream.Gcp;

internal static class GcpTelemetryModule
{
    [ModuleInitializer]
    internal static void Initialize() => CerbiStreamGcp.Register();
}
