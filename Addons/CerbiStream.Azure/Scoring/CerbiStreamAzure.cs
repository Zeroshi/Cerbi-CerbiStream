using CerbiStream.Azure.Scoring;
using CerbiStream.Scoring;

namespace CerbiStream.Azure;

/// <summary>Registers Azure Service Bus scoring with CerbiStream core.</summary>
public static class CerbiStreamAzure
{
    /// <summary>
    /// Registers the Azure Service Bus scoring shipper when no factory is configured yet.
    /// Safe to call repeatedly; uses <see cref="ScoringServiceFactory.TrySetCreate"/>.
    /// </summary>
    public static void Register()
    {
        ScoringServiceFactory.TrySetCreate(static (options, sbOptions) => new ScoringService(options, sbOptions));
    }
}
