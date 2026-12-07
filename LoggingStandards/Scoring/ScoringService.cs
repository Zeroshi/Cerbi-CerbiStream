using System;
using System.Reflection;
using System.Threading;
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
    /// The CerbiStream.Azure package installs a default via <see cref="TrySetCreate"/> so an
    /// explicitly assigned <see cref="Create"/> is never overwritten by lazy discovery.
    /// </summary>
    public static class ScoringServiceFactory
    {
        private static readonly object LoadGate = new();
        private static Func<ScoringOptions, ServiceBusOptions, IScoringService>? _create;

        /// <summary>
        /// Creates an <see cref="IScoringService"/> for Service Bus shipping when set.
        /// Explicit assignment always wins over add-on defaults.
        /// </summary>
        public static Func<ScoringOptions, ServiceBusOptions, IScoringService>? Create
        {
            get => _create;
            set => _create = value;
        }

        /// <summary>
        /// Installs a default factory only when none is configured yet.
        /// Used by CerbiStream.Azure so lazy load cannot clobber a custom <see cref="Create"/>.
        /// </summary>
        public static bool TrySetCreate(Func<ScoringOptions, ServiceBusOptions, IScoringService> factory)
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            return Interlocked.CompareExchange(ref _create, factory, null) == null;
        }

        /// <summary>
        /// Creates a scoring service when a factory is registered; otherwise returns null.
        /// </summary>
        public static IScoringService? TryCreate(ScoringOptions options, ServiceBusOptions serviceBusOptions)
        {
            EnsureAzureAddonLoaded();
            return _create?.Invoke(options, serviceBusOptions);
        }

        private static void EnsureAzureAddonLoaded()
        {
            // If a factory is already present (custom or default), nothing to do.
            if (_create != null) return;

            lock (LoadGate)
            {
                if (_create != null) return;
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
            }
        }
    }
}
