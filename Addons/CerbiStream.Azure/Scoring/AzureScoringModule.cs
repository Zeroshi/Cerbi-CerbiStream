using System.Runtime.CompilerServices;

namespace CerbiStream.Azure;

internal static class AzureScoringModule
{
    [ModuleInitializer]
    internal static void Initialize() => CerbiStreamAzure.Register();
}
