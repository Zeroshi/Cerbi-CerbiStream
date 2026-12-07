using Cerbi.Governance;
using CerbiClientLogging.Interfaces;
using CerbiStream.Classes.FileLogging;
using CerbiStream.FileLogging;
using CerbiStream.Logging.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Linq;
using CerbiStream.Observability;
using Microsoft.AspNetCore.Builder;
using CerbiStream.Encryption; // EncryptionFactory
using static CerbiStream.Interfaces.IEncryptionTypeProvider;
using CerbiStream.GovernanceRuntime.Governance;
using CerbiStream.Services;

namespace CerbiStream.Configuration
{
    /// <summary>
    /// Extension methods for adding CerbiStream to your application.
    /// </summary>
    /// <example>
    /// Minimal setup (zero-config, just works):
    /// <code>
    /// builder.Logging.AddCerbiStream();
    /// </code>
    /// 
    /// With governance enabled:
    /// <code>
    /// builder.Logging.AddCerbiStream(options => options.EnableDeveloperMode());
    /// </code>
    /// 
    /// Production setup:
    /// <code>
    /// builder.Logging.AddCerbiStream(options => options
    ///     .ForProduction()
    ///     .WithGovernanceProfile("myapp"));
    /// </code>
    /// </example>
    public static class CerbiStreamExtensions
    {
        private const string DefaultGovernanceFileName = "cerbi_governance.json";

        // Canonical Dashboard Profile JSON accepted by Cerbi.Governance.Runtime FileGovernanceSource.
        // Do not emit a root-level LoggingProfiles wrapper with canonical Profile markers such as Version.
        private const string DefaultGovernanceContent = @"{
  ""name"": ""default"",
  ""appName"": ""CerbiStream"",
  ""version"": ""1.0.0"",
  ""status"": ""Published"",
  ""allowRelax"": false,
  ""disallowedFields"": [""password"", ""ssn"", ""creditCard"", ""secret"", ""token"", ""apiKey""],
  ""fieldSeverities"": {
    ""password"": ""Forbidden"",
    ""ssn"": ""Forbidden"",
    ""creditCard"": ""Forbidden"",
    ""secret"": ""Forbidden"",
    ""token"": ""Forbidden"",
    ""apiKey"": ""Forbidden""
  }
}";

        /// <summary>
        /// Adds CerbiStream logging with zero configuration. Just works out of the box.
        /// Auto-detects environment variables if set, otherwise uses developer mode defaults.
        /// Creates a default governance policy if none exists.
        /// </summary>
        /// <remarks>
        /// When governance is enabled (the default), every registered <see cref="ILoggerProvider"/>
        /// is wrapped so Host/WebApplication defaults and user sinks (console, Seq, App Insights,
        /// file fallback, etc.) keep flowing and are redacted. Use
        /// <see cref="CerbiStreamOptions.WithUngovernedProvider{TProvider}"/> to exclude a sink.
        /// </remarks>
        /// <example>
        /// <code>
        /// // That's it! One line to add secure, governed logging:
        /// builder.Logging.AddCerbiStream();
        /// 
        /// // Behavior controlled by environment variables:
        /// // CERBISTREAM_MODE=production ? production settings
        /// // CERBISTREAM_MODE=development ? development settings (default)
        /// </code>
        /// </example>
        public static ILoggingBuilder AddCerbiStream(this ILoggingBuilder builder)
        {
            // Auto-detect: if environment variables are set, use them; otherwise use developer mode
            if (CerbiStreamOptions.ShouldUseEnvironmentConfig())
            {
                return builder.AddCerbiStream(options => options.FromEnvironment());
            }
            return builder.AddCerbiStream(options => options.EnableDeveloperMode());
        }

        /// <summary>
        /// Adds CerbiStream logging configured entirely from environment variables.
        /// Use this when you want explicit environment-based configuration.
        /// </summary>
        /// <example>
        /// <code>
        /// // Explicit environment configuration
        /// builder.Logging.AddCerbiStreamFromEnvironment();
        /// </code>
        /// </example>
        public static ILoggingBuilder AddCerbiStreamFromEnvironment(this ILoggingBuilder builder)
        {
            return builder.AddCerbiStream(options => options.FromEnvironment());
        }

        /// <summary>
        /// Adds CerbiStream logging with custom configuration.
        /// </summary>
        /// <param name="builder">The logging builder.</param>
        /// <param name="configureOptions">Action to configure CerbiStream options.</param>
        /// <example>
        /// <code>
        /// builder.Logging.AddCerbiStream(options => options
        ///     .ForProduction()
        ///     .WithGovernanceProfile("myservice")
        ///     .WithQueueRetries(true, retryCount: 3));
        /// </code>
        /// </example>
        public static ILoggingBuilder AddCerbiStream(
            this ILoggingBuilder builder,
            Action<CerbiStreamOptions> configureOptions)
        {
            var options = new CerbiStreamOptions();
            configureOptions(options);

            // Relax() wrapper async console (MEL adapter dispatcher is owned by CerbiStreamLoggerProvider).
            if (options.EnableAsyncConsoleOutput)
            {
                CerbiStream.Extensions.CerbiLoggerWrapper.EnableAsyncConsole();
            }

            // Register CerbiStream options and logger provider
            builder.Services.AddSingleton(options);

            // Check if scoring should be enabled (tenantId in governance config or explicit queue config)
            var governancePath = options.GovernanceConfigPath 
                ?? Environment.GetEnvironmentVariable("CERBI_GOVERNANCE_PATH")
                ?? Path.Combine(AppContext.BaseDirectory, DefaultGovernanceFileName);
            var tenantIdFromConfig = TryGetTenantIdFromGovernanceConfig(governancePath);
            var hasServiceBusQueue = !options.DisableQueueSending
                && LooksLikeServiceBusConnectionString(options.QueueHost);
            var scoringEnabled = !string.IsNullOrWhiteSpace(tenantIdFromConfig) || hasServiceBusQueue;

            // Register scoring only when a real Service Bus connection string is configured and
            // CerbiStream.Azure (or another ScoringServiceFactory registrant) is referenced.
            if (scoringEnabled && hasServiceBusQueue)
            {
                builder.Services.AddSingleton<Scoring.IScoringService>(sp =>
                {
                    Console.WriteLine($"[CerbiStream.Scoring] Enabled - TenantId: {tenantIdFromConfig ?? "from options"}, Queue: {options.QueueName}");
                    var scoringOptions = new Scoring.ScoringOptions { Enabled = true, LicenseAllowsScoring = true };
                    var sbOptions = new Scoring.ServiceBusOptions
                    {
                        ConnectionString = options.QueueHost,
                        QueueName = options.QueueName ?? "cerbishield.log-scoring"
                    };
                    return Scoring.ScoringServiceFactory.TryCreate(scoringOptions, sbOptions)
                        ?? throw new InvalidOperationException(
                            "Service Bus scoring requires the CerbiStream.Azure package (or CerbiStream.All). " +
                            "Install it so ScoringServiceFactory can create the shipper.");
                });
            }
            else if (!string.IsNullOrWhiteSpace(tenantIdFromConfig) && !hasServiceBusQueue)
            {
                Console.WriteLine($"[CerbiStream.Scoring] TenantId found ({tenantIdFromConfig}) but no queue configured - scoring disabled");
            }

            // Governance wraps every registered ILoggerProvider (including Host defaults and
            // providers added before/after this call). Do not ClearProviders — that would drop
            // user sinks. Opt out per type with WithUngovernedProvider<T>().
            if (options.EnableGovernanceChecks)
            {
                var profile = string.IsNullOrWhiteSpace(options.GovernanceProfileName) ? "default" : options.GovernanceProfileName;
                var path = options.GovernanceConfigPath ?? Environment.GetEnvironmentVariable("CERBI_GOVERNANCE_PATH");

                builder.Services.AddSingleton(sp =>
                    new GovernanceRuntimeAdapter(profile, path, CreateGovernanceSummarySink(options, tenantIdFromConfig)));

                // Optional legacy inner factory: register its providers alongside host sinks (also wrapped).
                if (options.InnerFactoryProvider != null)
                {
                    var innerFactory = options.InnerFactoryProvider;
                    builder.Services.AddSingleton<ILoggerProvider>(sp =>
                        new FactoryForwardingLoggerProvider(innerFactory.Invoke()));
                }

                ReplaceLoggerFactoryWithGoverningFactory(builder.Services);
            }
            else
            {
                builder.Services.AddSingleton<ILoggerProvider, CerbiStreamLoggerProvider>();
            }

            // Governance runtime validator (available to consumers)
            builder.Services.AddSingleton<RuntimeGovernanceValidator>(sp =>
            {
                var settings = new RuntimeGovernanceSettings();
                var source = new FileGovernanceSource(settings.ConfigPath, settings.Profile);
                return new RuntimeGovernanceValidator(
                    isEnabled: () => settings.Enabled,
                    profileName: settings.Profile,
                    source: source
                );
            });

            // Encryption service
            builder.Services.AddSingleton<IEncryption>(sp => EncryptionFactory.GetEncryption(options));

            // File fallback: always a normal ILoggerProvider. Under governance it is wrapped with
            // every other provider so file output is redacted (not an ungoverned sibling).
            if (options.FileFallback?.Enable == true)
            {
                var f = options.FileFallback;
                var fallbackOptions = new CerbiStream.Classes.FileLogging.FileFallbackOptions
                {
                    Enable = f.Enable,
                    PrimaryFilePath = f.PrimaryFilePath,
                    FallbackFilePath = f.FallbackFilePath,
                    RetryCount = f.RetryCount,
                    RetryDelay = f.RetryDelay,
                    MaxFileSizeBytes = f.MaxFileSizeBytes,
                    MaxFileAge = f.MaxFileAge,
                    EncryptionKey = f.EncryptionKey,
                    EncryptionIV = f.EncryptionIV
                };
                builder.Services.AddSingleton(fallbackOptions);
                builder.Services.AddSingleton<ILoggerProvider, FileFallbackProvider>();

                if (options.EncryptionMode != EncryptionType.None)
                {
                    builder.Services.AddSingleton<EncryptedFileRotator>(sp =>
                    {
                        var opts = sp.GetRequiredService<CerbiStream.Classes.FileLogging.FileFallbackOptions>();
                        var enc = sp.GetRequiredService<IEncryption>();
                        return new EncryptedFileRotator(opts, enc);
                    });
                    builder.Services.AddHostedService<EncryptedFileRotationService>();
                }
            }

            builder.Services.AddHostedService<HealthHostedService>(sp => new HealthHostedService(sp.GetRequiredService<ILogger<HealthHostedService>>()));

            if (options.TelemetryProvider != null)
            {
            Metrics.TelemetryProvider = options.TelemetryProvider;
            }

            // Auto-generate default governance config if missing and governance is enabled
            EnsureGovernanceConfigExists(options);

            return builder;
        }

        /// <summary>
        /// Registers a lightweight health and metrics endpoint integration for ASP.NET Core.
        /// </summary>
        public static ILoggingBuilder AddCerbiStreamHealthChecks(this ILoggingBuilder builder)
        {
            builder.Services.AddHealthChecks();
            builder.Services.AddSingleton<CerbiStream.Middleware.CerbiMetricsMiddleware>();
            return builder;
        }

        public static IApplicationBuilder UseCerbiStreamMetrics(this IApplicationBuilder app)
        {
            app.UseMiddleware<CerbiStream.Middleware.CerbiMetricsMiddleware>();
            return app;
        }

        /// <summary>
        /// Tries to extract tenantId from the governance config file.
        /// If tenantId exists, scoring will be enabled automatically.
        /// </summary>
        private static string? TryGetTenantIdFromGovernanceConfig(string? configPath)
        {
            if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
                return null;

            try
            {
                var json = File.ReadAllText(configPath);
                using var doc = System.Text.Json.JsonDocument.Parse(json);

                // Check for tenantId at root level
                if (doc.RootElement.TryGetProperty("tenantId", out var tenantIdProp) ||
                    doc.RootElement.TryGetProperty("TenantId", out tenantIdProp))
                {
                    var value = tenantIdProp.GetString();
                    if (!string.IsNullOrWhiteSpace(value) && value != "unknown")
                        return value;
                }
            }
            catch
            {
                // Silent fail - config parsing errors shouldn't break startup
            }

            return null;
        }

        private static IGovernanceSummarySink? CreateGovernanceSummarySink(CerbiStreamOptions options, string? tenantIdFromConfig)
        {
            if (string.IsNullOrWhiteSpace(options.GovernanceSummaryEndpoint))
                return null;

            var tenantId = options.GovernanceSummaryTenantId ?? tenantIdFromConfig ?? options.TenantId;
            if (string.IsNullOrWhiteSpace(tenantId))
                return null;

            return new GovernanceSummaryHttpShipper(new GovernanceSummaryHttpOptions
            {
                Endpoint = options.GovernanceSummaryEndpoint,
                ApiKey = options.GovernanceSummaryApiKey,
                TenantId = tenantId,
                AppName = options.ServiceName ?? options.ApplicationType ?? "unknown",
                ServiceName = options.ServiceName ?? options.ApplicationType ?? "unknown",
                Environment = EnvironmentDetector.Environment,
                GovernanceProfile = options.GovernanceProfileName,
                GovernanceProfileId = options.GovernanceProfileName,
                EmitterId = options.GovernanceSummaryEmitterId,
                StreamId = options.GovernanceSummaryStreamId,
                FlushIntervalSeconds = options.GovernanceSummaryFlushIntervalSeconds,
                SendAsync = options.GovernanceSummarySendAsync
            });
        }

        /// <summary>
        /// Ensures a governance config file exists. Creates one with sensible defaults if missing.
        /// </summary>
        private static void EnsureGovernanceConfigExists(CerbiStreamOptions options)
        {
            if (!options.EnableGovernanceChecks) return;

            var configPath = options.GovernanceConfigPath
                ?? Environment.GetEnvironmentVariable("CERBI_GOVERNANCE_PATH")
                ?? Path.Combine(AppContext.BaseDirectory, DefaultGovernanceFileName);

            if (!File.Exists(configPath))
            {
                try
                {
                    File.WriteAllText(configPath, DefaultGovernanceContent);
                    Console.WriteLine($"[CerbiStream] Created default governance config at: {configPath}");
                }
                catch
                {
                    // Silent fail - governance will use in-memory defaults
                }
            }
        }

        /// <summary>
        /// Replaces the DI <see cref="ILoggerFactory"/> so every <see cref="ILoggerProvider"/> is
        /// governance-wrapped at factory construction (covers providers registered before or after
        /// <c>AddCerbiStream</c> as long as they are in DI before the factory is resolved).
        /// </summary>
        private static void ReplaceLoggerFactoryWithGoverningFactory(IServiceCollection services)
        {
            var existing = services.Where(d => d.ServiceType == typeof(ILoggerFactory)).ToList();
            foreach (var descriptor in existing)
                services.Remove(descriptor);

            services.AddSingleton<ILoggerFactory>(sp =>
            {
                var opts = sp.GetRequiredService<CerbiStreamOptions>();
                var adapter = sp.GetRequiredService<GovernanceRuntimeAdapter>();
                var scoring = sp.GetService<Scoring.IScoringService>();
                var providers = sp.GetServices<ILoggerProvider>();
                var filterOptions = sp.GetService<IOptionsMonitor<LoggerFilterOptions>>();
                var factoryOptions = sp.GetService<IOptions<LoggerFactoryOptions>>();

                var inner = GoverningLoggerFactory.Create(
                    providers,
                    opts,
                    adapter,
                    scoring,
                    filterOptions,
                    factoryOptions);

                return new AdapterOwningLoggerFactory(inner, adapter, opts, scoring);
            });
        }

        private static bool LooksLikeServiceBusConnectionString(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString)) return false;
            return connectionString.IndexOf("Endpoint=", StringComparison.OrdinalIgnoreCase) >= 0
                && connectionString.IndexOf("sb://", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// Exposes an <see cref="ILoggerFactory"/> as a single <see cref="ILoggerProvider"/> so legacy
    /// <c>WithInnerFactoryProvider</c> sinks participate in wrap-all governance.
    /// </summary>
    internal sealed class FactoryForwardingLoggerProvider : ILoggerProvider
    {
        private readonly ILoggerFactory _factory;

        public FactoryForwardingLoggerProvider(ILoggerFactory factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        public ILogger CreateLogger(string categoryName) => _factory.CreateLogger(categoryName);

        public void Dispose() => _factory.Dispose();
    }
}
