using System;
using System.Reflection;
using System.Threading.Tasks;
using CerbiShield.Contracts.Scoring;

namespace CerbiStream.Scoring
{
    /// <summary>
    /// Options for score shipping.
    /// </summary>
    public class ScoringOptions
    {
        public bool Enabled { get; set; } = true;
        public bool LicenseAllowsScoring { get; set; } = true;
        public int MaxQueueSize { get; set; } = 10_000;
        public int FlushIntervalSeconds { get; set; } = 5;
        public int BatchSize { get; set; } = 100;
    }

    /// <summary>
    /// Options for Service Bus connection.
    /// </summary>
    public class ServiceBusOptions
    {
        public string ConnectionString { get; set; } = string.Empty;
        public string QueueName { get; set; } = "cerbishield.log-scoring";
    }

    /// <summary>
    /// Interface for score shipping.
    /// </summary>
    public interface IScoringService : IDisposable, IAsyncDisposable
    {
        void Enqueue(ScoringEventDto ev);
        Task FlushAndDisposeAsync();
    }

    /// <summary>
    /// Optional factory hook used by core when a real Service Bus connection string is configured.
    /// The CerbiStream.Azure package sets this via <c>CerbiStreamAzure.Register()</c>.
    /// </summary>
    public static class ScoringServiceFactory
    {
        private static readonly object LoadGate = new();
        private static bool _azureProbed;

        /// <summary>
        /// When set (typically by CerbiStream.Azure), creates an <see cref="IScoringService"/> for Service Bus shipping.
        /// </summary>
        public static Func<ScoringOptions, ServiceBusOptions, IScoringService>? Create { get; set; }

        /// <summary>
        /// Creates a scoring service when a factory is registered; otherwise returns null.
        /// </summary>
        public static IScoringService? TryCreate(ScoringOptions options, ServiceBusOptions serviceBusOptions)
        {
            EnsureAzureAddonLoaded();
            return Create?.Invoke(options, serviceBusOptions);
        }

        private static void EnsureAzureAddonLoaded()
        {
            if (_azureProbed) return;
            lock (LoadGate)
            {
                if (_azureProbed) return;
                try
                {
                    var type = Type.GetType("CerbiStream.Azure.CerbiStreamAzure, CerbiStream.Azure", throwOnError: false);
                    type?.GetMethod("Register", BindingFlags.Public | BindingFlags.Static)
                        ?.Invoke(null, null);
                }
                catch
                {
                    // Azure add-on not referenced.
                }
                _azureProbed = true;
            }
        }
    }
}
