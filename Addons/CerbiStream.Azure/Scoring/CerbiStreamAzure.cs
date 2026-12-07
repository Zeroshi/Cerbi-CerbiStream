using System.Threading;
using CerbiStream.Azure.Scoring;
using CerbiStream.Scoring;

namespace CerbiStream.Azure;

/// <summary>Registers Azure Service Bus scoring with CerbiStream core.</summary>
public static class CerbiStreamAzure
{
    private static int _registered;

    /// <summary>Idempotent registration of the Azure Service Bus scoring shipper.</summary>
    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1) return;
        ScoringServiceFactory.Create = static (options, sbOptions) => new ScoringService(options, sbOptions);
    }
}
