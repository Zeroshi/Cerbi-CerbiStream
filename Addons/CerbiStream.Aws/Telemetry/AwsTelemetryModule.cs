using System.Runtime.CompilerServices;

namespace CerbiStream.Aws;

internal static class AwsTelemetryModule
{
    [ModuleInitializer]
    internal static void Initialize() => CerbiStreamAws.Register();
}
