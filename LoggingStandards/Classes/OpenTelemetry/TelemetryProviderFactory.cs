using CerbiStream.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Reflection;

namespace CerbiStream.Classes.OpenTelemetry
{
    /// <summary>
    /// Creates telemetry providers by name. Vendor implementations register themselves from add-on packages.
    /// </summary>
    public static class TelemetryProviderFactory
    {
        private static readonly ConcurrentDictionary<string, Func<ITelemetryProvider>> Providers =
            new(StringComparer.OrdinalIgnoreCase);

        private static readonly (string TypeName, string AssemblyName)[] KnownRegistrars =
        {
            ("CerbiStream.ApplicationInsights.CerbiStreamApplicationInsights", "CerbiStream.ApplicationInsights"),
            ("CerbiStream.Datadog.CerbiStreamDatadog", "CerbiStream.Datadog"),
            ("CerbiStream.OpenTelemetry.CerbiStreamOpenTelemetry", "CerbiStream.OpenTelemetry"),
            ("CerbiStream.Aws.CerbiStreamAws", "CerbiStream.Aws"),
            ("CerbiStream.Gcp.CerbiStreamGcp", "CerbiStream.Gcp"),
        };

        private static readonly object LoadGate = new();
        private static bool _addonsProbed;

        /// <summary>
        /// Registers or replaces a telemetry provider factory under the given name.
        /// Prefer this for explicit/custom registrations that must win over add-on defaults.
        /// </summary>
        public static void Register(string providerName, Func<ITelemetryProvider> factory)
        {
            if (string.IsNullOrWhiteSpace(providerName))
                throw new ArgumentException("Provider name is required.", nameof(providerName));
            if (factory == null)
                throw new ArgumentNullException(nameof(factory));

            Providers[providerName.Trim()] = factory;
        }

        /// <summary>
        /// Registers a telemetry provider factory only when the name is not already present.
        /// Add-on packages use this for defaults so lazy discovery cannot overwrite a custom <see cref="Register"/>.
        /// </summary>
        public static bool TryRegister(string providerName, Func<ITelemetryProvider> factory)
        {
            if (string.IsNullOrWhiteSpace(providerName))
                throw new ArgumentException("Provider name is required.", nameof(providerName));
            if (factory == null)
                throw new ArgumentNullException(nameof(factory));

            return Providers.TryAdd(providerName.Trim(), factory);
        }

        public static ITelemetryProvider CreateTelemetryProvider(string providerName)
        {
            if (string.IsNullOrWhiteSpace(providerName))
                throw new ArgumentException("Provider name is required.", nameof(providerName));

            EnsureAddonAssembliesLoaded();

            if (Providers.TryGetValue(providerName.Trim(), out var factory))
                return factory();

            throw new ArgumentException(
                $"Unknown telemetry provider: {providerName}. Install the matching CerbiStream add-on " +
                "(CerbiStream.ApplicationInsights, CerbiStream.Datadog, CerbiStream.OpenTelemetry, " +
                "CerbiStream.Aws, or CerbiStream.Gcp) or register a custom factory via TelemetryProviderFactory.Register.",
                nameof(providerName));
        }

        /// <summary>
        /// Invokes public <c>Register()</c> entry points on referenced add-on assemblies (default load context).
        /// Missing add-ons are ignored. Add-on registrars must use <see cref="TryRegister"/>.
        /// </summary>
        public static void EnsureAddonAssembliesLoaded()
        {
            if (_addonsProbed) return;
            lock (LoadGate)
            {
                if (_addonsProbed) return;
                foreach (var (typeName, assemblyName) in KnownRegistrars)
                {
                    try
                    {
                        var type = Type.GetType($"{typeName}, {assemblyName}", throwOnError: false);
                        type?.GetMethod("Register", BindingFlags.Public | BindingFlags.Static)
                            ?.Invoke(null, null);
                    }
                    catch
                    {
                        // Add-on not referenced or failed to load — ignore.
                    }
                }
                _addonsProbed = true;
            }
        }
    }
}
