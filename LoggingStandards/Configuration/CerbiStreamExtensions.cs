using Cerbi.Governance;
using CerbiClientLogging.Interfaces;
using CerbiStream.Classes.FileLogging;
using CerbiStream.FileLogging;
using CerbiStream.Logging.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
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
        /// When governance is enabled (the default), sibling MEL providers are cleared and
        /// console is registered as the governed inner sink so Host/WebApplication apps do
        /// not leak unredacted PII through the default <c>AddConsole</c> provider.
        /// Wire production sinks with <see cref="CerbiStreamOptions.WithInnerFactoryProvider"/>.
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

            // Register ScoringService only when a real Service Bus connection string is configured.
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
                    return new Scoring.ScoringService(scoringOptions, sbOptions);
                });
            }
            else if (!string.IsNullOrWhiteSpace(tenantIdFromConfig) && !hasServiceBusQueue)
            {
                Console.WriteLine($"[CerbiStream.Scoring] TenantId found ({tenantIdFromConfig}) but no queue configured - scoring disabled");
            }

            // If governance is enabled, register GovernanceLoggerProvider; else plain MEL adapter.
            // Sibling providers (Host/WebApplication default AddConsole, AddDebug, etc.) are NOT
            // governed — clear them and route through an inner factory, matching AddCerbiGovernanceRuntime.
            if (options.EnableGovernanceChecks)
            {
                builder.ClearProviders();
                EnsureGovernedInnerFactory(options);

                builder.Services.AddSingleton<ILoggerProvider>(sp =>
                {
                    var innerFactory = options.InnerFactoryProvider!.Invoke();
                    var profile = string.IsNullOrWhiteSpace(options.GovernanceProfileName) ? "default" : options.GovernanceProfileName;
                    var path = options.GovernanceConfigPath ?? Environment.GetEnvironmentVariable("CERBI_GOVERNANCE_PATH");
                    var adapter = new GovernanceRuntimeAdapter(profile, path, CreateGovernanceSummarySink(options, tenantIdFromConfig));
                    var ScoringService = sp.GetService<Scoring.IScoringService>();
                    return new GovernanceLoggerProvider(innerFactory, adapter, options, ScoringService);
                });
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

            // File fallback registration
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
        /// Default the governed inner factory so zero-config apps emit redacted console output.
        /// Callers that already set <see cref="CerbiStreamOptions.WithInnerFactoryProvider"/> are left alone.
        /// </summary>
        private static void EnsureGovernedInnerFactory(CerbiStreamOptions options)
        {
            if (options.InnerFactoryProvider != null)
                return;

            if (options.EnableConsoleOutput)
            {
                options.WithInnerFactoryProvider(() => LoggerFactory.Create(b => b.AddConsole()));
                return;
            }

            // Production-style presets disable console; keep a no-op sink unless the caller wires one.
            options.WithInnerFactoryProvider(() => LoggerFactory.Create(_ => { }));
            Console.Error.WriteLine(
                "[CerbiStream] Governance is enabled but no inner sinks were configured and console output is off. " +
                "Call WithInnerFactoryProvider(() => LoggerFactory.Create(b => { b.AddConsole(); /* or your Serilog/OTel sinks */ })) " +
                "so redacted logs reach a destination. Sibling providers registered before AddCerbiStream are cleared " +
                "so they cannot bypass governance.");
        }

        private static bool LooksLikeServiceBusConnectionString(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString)) return false;
            return connectionString.IndexOf("Endpoint=", StringComparison.OrdinalIgnoreCase) >= 0
                && connectionString.IndexOf("sb://", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
