using CerbiStream.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;
using FileFallbackOptions = CerbiStream.Classes.FileLogging.FileFallbackOptions;

namespace CerbiStream.Logging.Configuration
{
    /// <summary>
    /// Configuration options for CerbiStream logging.
    /// Use fluent methods to configure, or use preset methods for common scenarios.
    /// </summary>
    /// <example>
    /// Quick setup for development:
    /// <code>
    /// builder.Logging.AddCerbiStream(); // Uses EnableDeveloperMode() by default
    /// </code>
    /// 
    /// Production setup:
    /// <code>
    /// builder.Logging.AddCerbiStream(o => o.ForProduction());
    /// </code>
    /// 
    /// Custom configuration:
    /// <code>
    /// builder.Logging.AddCerbiStream(o => o
    ///     .WithGovernanceChecks(true)
    ///     .WithQueueRetries(true, 5, 500)
    ///     .WithAesEncryption());
    /// </code>
    /// </example>
    public class CerbiStreamOptions
    {
        /// <summary>
        /// Configuration settings for local file fallback logging.
        /// </summary>
        public CerbiStream.Classes.FileLogging.FileFallbackOptions? FileFallback { get; set; }

        /// <summary>
        /// Enables async console output using background queue.
        /// </summary>
        public bool EnableAsyncConsoleOutput { get; private set; } = false;

        /// <summary>
        /// Defines the hosting model of the application (e.g., API, WebApp, Worker, Function).
        /// Helps classify logs for environment and scaling characteristics.
        /// </summary>
        public string? ApplicationType { get; private set; }

        /// <summary>
        /// Defines the business domain role of the service (e.g., IdentityService, PaymentService, OrderService).
        /// Useful for tracking log trends by business purpose.
        /// </summary>
        public string? ServiceType { get; private set; }

        /// <summary>
        /// Defines the target application type this service interacts with (optional).
        /// Helps when tracing cross-service communication.
        /// </summary>
        public string? TargetApplicationType { get; private set; }

        /// <summary>
        /// Defines the target service type this service interacts with (optional).
        /// Useful for dependency tracing.
        /// </summary>
        public string? TargetServiceType { get; private set; }

        /// <summary>
        /// Enables automatic enrichment of tracing metadata like TraceId, SpanId, ParentSpanId if available.
        /// Useful for lightweight distributed tracing.
        /// </summary>
        public bool EnableTracingEnrichment { get; private set; } = false;

        /// <summary>
        /// Type of queue backend to use (e.g., RabbitMQ, AzureQueue, Kafka).
        /// </summary>
        public string QueueType { get; private set; } = "RabbitMQ";

        /// <summary>
        /// Hostname or endpoint for the queue backend.
        /// </summary>
        public string QueueHost { get; private set; } = "localhost";

        /// <summary>
        /// Queue name to send logs to.
        /// </summary>
        public string QueueName { get; private set; } = "logs-queue";

        /// <summary>
        /// Enables additional environment metadata like CloudProvider, Region.
        /// </summary>
        public bool AdvancedMetadataEnabled { get; private set; } = false;

        /// <summary>
        /// Enables security-related metadata enrichment, e.g., masking user IDs.
        /// </summary>
        public bool SecurityMetadataEnabled { get; private set; } = false;

        /// <summary>
        /// Enables log output to local console for dev/debug scenarios.
        /// </summary>
        public bool EnableConsoleOutput { get; private set; } = true;

        /// <summary>
        /// Enables telemetry data enrichment if configured (e.g., OpenTelemetry).
        /// </summary>
        public bool EnableTelemetryEnrichment { get; private set; } = true;

        /// <summary>
        /// Enables metadata auto-injection into every log event.
        /// </summary>
        public bool EnableMetadataInjection { get; private set; } = true;

        /// <summary>
        /// Enables governance validation for structured log compliance.
        /// </summary>
        public bool EnableGovernanceChecks { get; private set; } = false;

        /// <summary>
        /// If true, logs will not be sent to a queue.
        /// Useful for benchmark or minimal setups.
        /// </summary>
        public bool DisableQueueSending { get; private set; } = false;

        /// <summary>
        /// Optional telemetry provider integration (OpenTelemetry, AppInsights).
        /// </summary>
        public ITelemetryProvider? TelemetryProvider { get; private set; }

        /// <summary>
        /// If true, also sends logs to telemetry provider if configured.
        /// </summary>
        public bool AlsoSendToTelemetry { get; private set; } = false;

        /// <summary>
        /// Payload encryption mode (None, Base64, AES legacy CBC-128, AES256GCM).
        /// </summary>
        public EncryptionType EncryptionMode { get; private set; } = EncryptionType.None;

        /// <summary>
        /// Symmetric encryption key (16 bytes for legacy AES, 32 bytes for AES-256-GCM).
        /// </summary>
        public byte[]? EncryptionKey { get; private set; }

        /// <summary>
        /// Symmetric encryption IV (Initialization Vector) for legacy AES-CBC.
        /// Not used by AES-256-GCM (per-message nonce is generated internally).
        /// </summary>
        public byte[]? EncryptionIV { get; private set; }

        /// <summary>
        /// Optional key-encapsulation provider (e.g. hybrid ML-KEM from CerbiStream.PostQuantum).
        /// When set with AES256GCM, each message uses an ephemeral DEK wrapped by this provider.
        /// </summary>
        public CerbiStream.Encryption.IKeyEncapsulation? KeyEncapsulation { get; private set; }

        /// <summary>
        /// Optional payload/batch signer (e.g. ML-DSA from CerbiStream.PostQuantum).
        /// </summary>
        public CerbiStream.Encryption.ILogPayloadSigner? PayloadSigner { get; private set; }

        /// <summary>
        /// Enable Polly retry logic when queue send fails.
        /// </summary>
        public bool EnableQueueRetries { get; private set; } = true;

        /// <summary>
        /// Number of retry attempts if queue send fails.
        /// </summary>
        public int QueueRetryCount { get; private set; } = 3;

        /// <summary>
        /// Delay between retry attempts (in milliseconds).
        /// </summary>
        public int QueueRetryDelayMilliseconds { get; private set; } = 200;

        // Additional configuration flags for operational modes
        public bool MinimalMode { get; private set; } = false;
        public bool FullMode { get; private set; } = false;

        /// <summary>
        /// Custom governance validation hook to enforce log compliance.
        /// </summary>
        public Func<string, Dictionary<string, object>, bool>? GovernanceValidator { get; private set; }

        // NEW: Governance wiring options for AddCerbiStream governance mode
        public string GovernanceProfileName { get; private set; } = "default";
        public string? GovernanceConfigPath { get; private set; }
        public Func<ILoggerFactory>? InnerFactoryProvider { get; set; }

        /// <summary>
        /// Provider types excluded from governance wrapping (intentional ungoverned sinks).
        /// </summary>
        public System.Collections.Generic.IReadOnlyCollection<System.Type> UngovernedProviderTypes => _ungovernedProviderTypes;

        private readonly System.Collections.Generic.HashSet<System.Type> _ungovernedProviderTypes = new();

        /// <summary>
        /// Obsolete clear-siblings opt-out. Governance now wraps providers instead of clearing them.
        /// Use <see cref="WithUngovernedProvider{TProvider}"/> for an intentional ungoverned sink.
        /// </summary>
        [System.Obsolete("AddCerbiStream no longer clears sibling providers; it wraps them. Use WithUngovernedProvider<T>() to exclude a sink from governance.")]
        public bool PreserveSiblingProviders { get; private set; }

        public string? GovernanceSummaryEndpoint { get; private set; }
        public string? GovernanceSummaryApiKey { get; private set; }
        public string? GovernanceSummaryTenantId { get; private set; }
        public string? GovernanceSummaryEmitterId { get; private set; }
        public string? GovernanceSummaryStreamId { get; private set; }
        public int GovernanceSummaryFlushIntervalSeconds { get; private set; } = 30;
        public Func<System.Net.Http.HttpRequestMessage, System.Threading.CancellationToken, System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage>>? GovernanceSummarySendAsync { get; set; }

        /// <summary>
        /// Switches the configuration to Minimal Mode.
        /// Skips tracing enrichment for performance-focused environments.
        /// </summary>
        public CerbiStreamOptions EnableMinimalMode()
        {
            MinimalMode = true;
            FullMode = false;
            EnableTracingEnrichment = false;
            return this;
        }

        /// <summary>
        /// Switches the configuration to Full Mode.
        /// Enables full tracing enrichment for comprehensive observability.
        /// </summary>
        public CerbiStreamOptions EnableFullMode()
        {
            MinimalMode = false;
            FullMode = true;
            EnableTracingEnrichment = true;
            return this;
        }

        public CerbiStreamOptions WithAsyncConsoleOutput(bool enabled = true)
        {
            EnableAsyncConsoleOutput = enabled;
            return this;
        }


        /// <summary>
        /// Sets the application hosting model, business service role, and optional service name.
        /// ServiceName is automatically set from applicationType if not explicitly provided,
        /// ensuring the scoring payload always carries a meaningful AppName.
        /// </summary>
        public CerbiStreamOptions WithApplicationIdentity(string applicationType, string serviceType, string? serviceName = null)
        {
            ApplicationType = applicationType;
            ServiceType = serviceType;
            // Always set ServiceName: explicit value takes priority, otherwise use applicationType.
            // ServiceName drives AppName in ScoringEventDto for CerbiShield dashboard traceability.
            ServiceName = !string.IsNullOrWhiteSpace(serviceName) ? serviceName : applicationType;
            return this;
        }

        /// <summary>
        /// Sets target system details for enhanced cross-system tracing.
        /// </summary>
        public CerbiStreamOptions WithTargetSystem(string targetApplicationType, string targetServiceType)
        {
            TargetApplicationType = targetApplicationType;
            TargetServiceType = targetServiceType;
            return this;
        }

        /// <summary>
        /// Enables or disables automatic tracing enrichment into log metadata.
        /// </summary>
        public CerbiStreamOptions WithTracingEnrichment(bool enabled = true)
        {
            EnableTracingEnrichment = enabled;
            return this;
        }

        /// <summary>
        /// Logical service name used to tag logs (e.g., OrderService, AuthService).
        /// Helps distinguish different services inside the same app environment.
        /// Also used as AppName in ScoringEventDto for CerbiShield dashboard traceability.
        /// </summary>
        public string? ServiceName { get; private set; }

        /// <summary>
        /// Name of the root application or client that triggered the logging.
        /// Helps with distributed tracing and identifying origin points.
        /// </summary>
        public string? OriginApp { get; private set; }

        /// <summary>
        /// Tenant identifier for multi-tenant support. Required for ScoringEventDto.
        /// </summary>
        public string? TenantId { get; private set; }

        /// <summary>
        /// Sets the tenant identifier for multi-tenant scoring.
        /// </summary>
        public CerbiStreamOptions WithTenantId(string tenantId)
        {
            TenantId = tenantId;
            return this;
        }

        /// <summary>
        /// Sets the logical service name for scoring identity.
        /// This value is used as AppName in ScoringEventDto for CerbiShield dashboards.
        /// </summary>
        public CerbiStreamOptions WithServiceName(string serviceName)
        {
            ServiceName = serviceName;
            return this;
        }

        /// <summary>
        /// Sets the origin application name for distributed tracing.
        /// </summary>
        public CerbiStreamOptions WithOriginApp(string originApp)
        {
            OriginApp = originApp;
            return this;
        }

        public CerbiStreamOptions WithEncryptionKey(byte[] key, byte[] iv)
        {
            EncryptionKey = key;
            EncryptionIV = iv;
            return this;
        }

        /// <summary>
        /// Sets a symmetric key without a static IV (for AES-256-GCM).
        /// </summary>
        public CerbiStreamOptions WithEncryptionKey(byte[] key)
        {
            EncryptionKey = key;
            return this;
        }

        public CerbiStreamOptions WithEncryptionMode(EncryptionType type)
        {
            EncryptionMode = type;
            return this;
        }

        public CerbiStreamOptions WithKeyEncapsulation(CerbiStream.Encryption.IKeyEncapsulation keyEncapsulation)
        {
            KeyEncapsulation = keyEncapsulation ?? throw new ArgumentNullException(nameof(keyEncapsulation));
            return this;
        }

        public CerbiStreamOptions WithPayloadSigner(CerbiStream.Encryption.ILogPayloadSigner signer)
        {
            PayloadSigner = signer ?? throw new ArgumentNullException(nameof(signer));
            return this;
        }

        public CerbiStreamOptions WithoutEncryption() => WithEncryptionMode(EncryptionType.None);
        public CerbiStreamOptions WithBase64Encryption() => WithEncryptionMode(EncryptionType.Base64);
        public CerbiStreamOptions WithAesEncryption() => WithEncryptionMode(EncryptionType.AES);

        /// <summary>
        /// Recommended content encryption: AES-256-GCM with versioned envelope.
        /// Provide a 32-byte key via <see cref="WithEncryptionKey(byte[])"/>, or configure
        /// <see cref="WithKeyEncapsulation"/> for per-message DEK wrapping.
        /// </summary>
        public CerbiStreamOptions WithAes256GcmEncryption() => WithEncryptionMode(EncryptionType.AES256GCM);

        public CerbiStreamOptions WithQueue(string type, string host, string name)
        {
            QueueType = type;
            QueueHost = host;
            QueueName = name;
            return this;
        }

        public CerbiStreamOptions WithQueueRetries(bool enabled, int retryCount = 3, int delayMilliseconds = 200)
        {
            EnableQueueRetries = enabled;
            QueueRetryCount = retryCount;
            QueueRetryDelayMilliseconds = delayMilliseconds;
            return this;
        }

        public CerbiStreamOptions WithTelemetryProvider(ITelemetryProvider provider)
        {
            TelemetryProvider = provider;
            return this;
        }

        public CerbiStreamOptions WithAdvancedMetadata(bool enabled = true)
        {
            AdvancedMetadataEnabled = enabled;
            return this;
        }

        public CerbiStreamOptions WithSecurityMetadata(bool enabled = true)
        {
            SecurityMetadataEnabled = enabled;
            return this;
        }

        public CerbiStreamOptions WithConsoleOutput(bool enabled = true)
        {
            EnableConsoleOutput = enabled;
            return this;
        }

        public CerbiStreamOptions WithTelemetryEnrichment(bool enabled = true)
        {
            EnableTelemetryEnrichment = enabled;
            return this;
        }

        public CerbiStreamOptions WithMetadataInjection(bool enabled = true)
        {
            EnableMetadataInjection = enabled;
            return this;
        }

        public CerbiStreamOptions WithTelemetryLogging(bool enabled = true)
        {
            AlsoSendToTelemetry = enabled;
            return this;
        }

        /// <summary>
        /// Enables or disables runtime governance validation and redaction.
        /// When enabled, <c>AddCerbiStream</c> wraps every registered <see cref="ILoggerProvider"/> (use
        /// <see cref="WithUngovernedProvider{TProvider}"/> to exclude a sink).
        /// </summary>
        public CerbiStreamOptions WithGovernanceChecks(bool enabled = true)
        {
            EnableGovernanceChecks = enabled;
            return this;
        }

        /// <summary>
        /// Disables (default true) or re-enables outbound queue/scoring sends.
        /// </summary>
        public CerbiStreamOptions WithDisableQueue(bool disabled = true)
        {
            DisableQueueSending = disabled;
            return this;
        }

        /// <summary>
        /// Supplies a custom governance validation hook and enables governance checks.
        /// </summary>
        public CerbiStreamOptions WithGovernanceValidator(Func<string, Dictionary<string, object>, bool> validator)
        {
            GovernanceValidator = validator;
            EnableGovernanceChecks = true;
            return this;
        }

        /// <summary>
        /// Selects the profile name loaded from <c>cerbi_governance.json</c> (default: <c>default</c>).
        /// </summary>
        public CerbiStreamOptions WithGovernanceProfile(string profileName)
        {
            GovernanceProfileName = string.IsNullOrWhiteSpace(profileName) ? "default" : profileName;
            return this;
        }

        /// <summary>
        /// Sets an explicit path to the governance policy file (overrides <c>CERBI_GOVERNANCE_PATH</c>).
        /// </summary>
        public CerbiStreamOptions WithGovernanceConfigPath(string? path)
        {
            GovernanceConfigPath = path;
            return this;
        }

        /// <summary>
        /// Legacy helper for <see cref="Microsoft.Extensions.Logging.CerbiGovernanceRuntimeExtensions.AddCerbiGovernanceRuntime"/>.
        /// With <c>AddCerbiStream</c>, prefer registering sinks on the logging builder; they are wrapped automatically.
        /// When set, the factory's providers are also registered and wrapped with the host providers.
        /// </summary>
        public CerbiStreamOptions WithInnerFactoryProvider(Func<ILoggerFactory> provider)
        {
            InnerFactoryProvider = provider;
            return this;
        }

        /// <summary>
        /// Excludes a provider type from governance wrapping. That sink receives original (ungoverned) events.
        /// </summary>
        /// <typeparam name="TProvider">Concrete <see cref="ILoggerProvider"/> type to leave ungoverned.</typeparam>
        public CerbiStreamOptions WithUngovernedProvider<TProvider>()
            where TProvider : ILoggerProvider
        {
            _ungovernedProviderTypes.Add(typeof(TProvider));
            return this;
        }

        /// <summary>
        /// Excludes a provider type from governance wrapping. That sink receives original (ungoverned) events.
        /// </summary>
        public CerbiStreamOptions WithUngovernedProvider(Type providerType)
        {
            if (providerType is null) throw new ArgumentNullException(nameof(providerType));
            if (!typeof(ILoggerProvider).IsAssignableFrom(providerType))
                throw new ArgumentException($"Type {providerType.FullName} does not implement ILoggerProvider.", nameof(providerType));
            _ungovernedProviderTypes.Add(providerType);
            return this;
        }

        /// <summary>
        /// Returns true when <paramref name="provider"/> was opted out of governance wrapping.
        /// </summary>
        public bool IsUngovernedProvider(ILoggerProvider provider)
        {
            if (provider is null) return false;
            var type = provider.GetType();
            foreach (var excluded in _ungovernedProviderTypes)
            {
                if (excluded.IsAssignableFrom(type))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Obsolete. Governance wraps siblings instead of clearing them.
        /// Use <see cref="WithUngovernedProvider{TProvider}"/> for intentional ungoverned sinks.
        /// </summary>
        [System.Obsolete("AddCerbiStream no longer clears sibling providers; it wraps them. Use WithUngovernedProvider<T>() to exclude a sink from governance.")]
        public CerbiStreamOptions WithPreserveSiblingProviders(bool preserve = true)
        {
            PreserveSiblingProviders = preserve;
            return this;
        }

        /// <summary>
        /// Configures optional HTTP shipping of aggregate governance summary events.
        /// </summary>
        public CerbiStreamOptions WithGovernanceSummary(
            string endpoint,
            string? tenantId = null,
            string? apiKey = null,
            string? emitterId = null,
            string? streamId = null,
            int flushIntervalSeconds = 30)
        {
            GovernanceSummaryEndpoint = endpoint;
            GovernanceSummaryTenantId = tenantId;
            GovernanceSummaryApiKey = apiKey;
            GovernanceSummaryEmitterId = emitterId;
            GovernanceSummaryStreamId = streamId;
            GovernanceSummaryFlushIntervalSeconds = flushIntervalSeconds;
            return this;
        }

        /// <summary>
        /// Enables local file fallback logging with the provided options.
        /// </summary>
        public CerbiStreamOptions WithFileFallback(CerbiStream.Classes.FileLogging.FileFallbackOptions options)
        {
            FileFallback = options;
            return this;
        }

        /// <summary>
        /// Enables file fallback logging using default fallback path.
        /// </summary>
        public CerbiStreamOptions WithFileFallback()
        {
            FileFallback = new FileFallbackOptions
            {
                Enable = true,
                FallbackFilePath = "logs/log-fallback.json",
                PrimaryFilePath = "logs/log-primary.json"
            };
            ValidateFallbackOptions();
            return this;
        }

        /// <summary>
        /// Enables file fallback logging with a custom fallback file path.
        /// </summary>
        public CerbiStreamOptions WithFileFallback(string fallbackFilePath)
        {
            FileFallback = new FileFallbackOptions
            {
                Enable = true,
                FallbackFilePath = fallbackFilePath,
                PrimaryFilePath = "logs/log-primary.json"
            };
            ValidateFallbackOptions();
            return this;
        }

        /// <summary>
        /// Enables file fallback logging with both custom fallback and primary paths.
        /// </summary>
        public CerbiStreamOptions WithFileFallback(string fallbackFilePath, string primaryFilePath)
        {
            FileFallback = new FileFallbackOptions
            {
                Enable = true,
                FallbackFilePath = fallbackFilePath,
                PrimaryFilePath = primaryFilePath
            };
            ValidateFallbackOptions();
            return this;
        }

        /// <summary>
        /// Enables file fallback logging with encryption options.
        /// </summary>
        public CerbiStreamOptions WithEncryptedFallback(string fallbackFilePath, string primaryFilePath, string encryptionKey, string encryptionIV)
        {
            FileFallback = new FileFallbackOptions
            {
                Enable = true,
                FallbackFilePath = fallbackFilePath,
                PrimaryFilePath = primaryFilePath,
                EncryptionKey = encryptionKey,
                EncryptionIV = encryptionIV
            };
            ValidateFallbackOptions();
            return this;
        }

        /// <summary>
        /// Enables file fallback logging with encryption and file limits.
        /// </summary>
        public CerbiStreamOptions WithEncryptedFallback(string fallbackFilePath, string primaryFilePath, string encryptionKey, string encryptionIV, long maxFileSizeBytes, TimeSpan maxFileAge)
        {
            FileFallback = new FileFallbackOptions
            {
                Enable = true,
                FallbackFilePath = fallbackFilePath,
                PrimaryFilePath = primaryFilePath,
                EncryptionKey = encryptionKey,
                EncryptionIV = encryptionIV,
                MaxFileSizeBytes = maxFileSizeBytes,
                MaxFileAge = maxFileAge
            };
            ValidateFallbackOptions();
            return this;
        }

        /// <summary>
        /// Validates fallback options to prevent misconfiguration.
        /// </summary>
        private void ValidateFallbackOptions()
        {
            if (FileFallback == null)
                throw new InvalidOperationException("FileFallback options must be configured.");

            if (string.IsNullOrWhiteSpace(FileFallback.FallbackFilePath))
                throw new ArgumentException("FallbackFilePath must be provided.");

            if (string.IsNullOrWhiteSpace(FileFallback.PrimaryFilePath))
                throw new ArgumentException("PrimaryFilePath must be provided.");

            if (FileFallback.MaxFileSizeBytes < 1024)
                throw new ArgumentException("MaxFileSizeBytes must be at least 1KB.");

            if (!string.IsNullOrEmpty(FileFallback.EncryptionKey) ^ !string.IsNullOrEmpty(FileFallback.EncryptionIV))
                throw new ArgumentException("Both EncryptionKey and EncryptionIV must be provided together.");
        }

        /// <summary>
        /// Legacy production preset. Prefer <see cref="ForProduction"/>, which also enables retries and full mode.
        /// </summary>
        [Obsolete("Use ForProduction() instead. EnableProductionMode() does not enable queue retries or full mode.")]
        public CerbiStreamOptions EnableProductionMode()
        {
            return WithTelemetryLogging(true)
                .WithConsoleOutput(false)
                .WithTelemetryEnrichment(true)
                .WithMetadataInjection(true)
                .WithGovernanceChecks(true)
                .WithDisableQueue(false);
        }

        /// <summary>
        /// Legacy alias for the performance preset. Prefer <see cref="ForPerformance"/>.
        /// </summary>
        [Obsolete("Use ForPerformance() instead.")]
        public CerbiStreamOptions EnableBenchmarkMode()
        {
            return WithConsoleOutput(false)
                .WithTelemetryEnrichment(false)
                .WithMetadataInjection(false)
                .WithGovernanceChecks(false)
                .WithDisableQueue(true);
        }

        /// <summary>
        /// Developer console + telemetry enrichment with governance disabled.
        /// Prefer <see cref="EnableDeveloperMode"/> when you want PII protection in development.
        /// </summary>
        [Obsolete("Prefer EnableDeveloperMode() (governance on). This preset disables governance/redaction.")]
        public CerbiStreamOptions EnableDeveloperModeWithTelemetry()
        {
            return WithTelemetryLogging(true)
                .WithConsoleOutput(true)
                .WithTelemetryEnrichment(true)
                .WithMetadataInjection(true)
                .WithGovernanceChecks(false);
        }

        /// <summary>
        /// Developer console without telemetry enrichment; governance disabled.
        /// Prefer <see cref="EnableDeveloperMode"/> for governed development, or <see cref="EnableDevModeMinimal"/> for a plain console adapter.
        /// </summary>
        [Obsolete("Prefer EnableDeveloperMode() (governance on) or EnableDevModeMinimal() (plain console adapter). This preset disables governance/redaction.")]
        public CerbiStreamOptions EnableDeveloperModeWithoutTelemetry()
        {
            return WithTelemetryLogging(false)
                .WithConsoleOutput(true)
                .WithTelemetryEnrichment(false)
                .WithMetadataInjection(true)
                .WithGovernanceChecks(false);
        }

        /// <summary>
        /// Plain MEL console adapter with governance, queue, and enrichment off.
        /// Useful for micro-benchmarks; not a governed logging setup.
        /// </summary>
        public CerbiStreamOptions EnableDevModeMinimal()
        {
            return WithTelemetryLogging(false)
                .WithConsoleOutput(true)
                .WithTelemetryEnrichment(false)
                .WithMetadataInjection(false)
                .WithGovernanceChecks(false)
                .WithDisableQueue(true); // No Service Bus / scoring attempts in minimal/dev
        }

        // ============================================
        // DEVELOPER-FIRST PRESET METHODS
        // ============================================

        /// <summary>
        /// 🚀 Quick setup for development. Console output enabled, governance auto-configured.
        /// This is the default when calling AddCerbiStream() with no parameters.
        /// </summary>
        /// <example>
        /// <code>
        /// builder.Logging.AddCerbiStream(); // Uses this preset automatically
        /// // or explicitly:
        /// builder.Logging.AddCerbiStream(o => o.EnableDeveloperMode());
        /// </code>
        /// </example>
        public CerbiStreamOptions EnableDeveloperMode()
        {
            return WithConsoleOutput(true)
                .WithTelemetryEnrichment(false)
                .WithMetadataInjection(true)
                .WithGovernanceChecks(true)  // PII protection even in dev
                .WithDisableQueue(true)       // No queue in dev by default
                .EnableMinimalMode();
        }

        /// <summary>
        /// Production-ready configuration with full governance and enrichment.
        /// CerbiStream’s own console flag is off; register host sinks normally — they are wrapped.
        /// Queue/scoring stay inactive until <see cref="WithQueue"/> is given a real Azure Service Bus connection string
        /// (<c>Endpoint=sb://...</c>). Default <c>localhost</c> does not open network connections.
        /// </summary>
        /// <example>
        /// <code>
        /// builder.Logging.AddConsole();
        /// builder.Logging.AddCerbiStream(o => o.ForProduction());
        /// </code>
        /// </example>
        public CerbiStreamOptions ForProduction()
        {
            return WithConsoleOutput(false)
                .WithTelemetryEnrichment(true)
                .WithMetadataInjection(true)
                .WithGovernanceChecks(true)
                .WithDisableQueue(false)
                .WithQueueRetries(true, 3, 200)
                .EnableFullMode();
        }

        /// <summary>
        /// 🧪 Testing configuration - governance enabled but no external dependencies.
        /// </summary>
        /// <example>
        /// <code>
        /// builder.Logging.AddCerbiStream(o => o.ForTesting());
        /// </code>
        /// </example>
        public CerbiStreamOptions ForTesting()
        {
            return WithConsoleOutput(true)
                .WithTelemetryEnrichment(false)
                .WithMetadataInjection(true)
                .WithGovernanceChecks(true)
                .WithDisableQueue(true);
        }

        /// <summary>
        /// Maximum performance floor: console, governance, enrichment, and queue all off.
        /// This is a no-output benchmark preset, not a production logging configuration.
        /// </summary>
        /// <example>
        /// <code>
        /// builder.Logging.AddCerbiStream(o => o.ForPerformance());
        /// </code>
        /// </example>
#pragma warning disable CS0618 // Prefer ForPerformance over obsolete EnableBenchmarkMode alias
        public CerbiStreamOptions ForPerformance()
        {
            return EnableBenchmarkMode();
        }
#pragma warning restore CS0618

        public bool ValidateLog(string profileName, Dictionary<string, object> logData)
        {
            if (GovernanceValidator is not null)
            {
                return GovernanceValidator(profileName, logData);
            }

            return true; // No validator configured; nothing to enforce.
        }

        public bool ShouldSkipQueueSend() => DisableQueueSending;

        public bool IsBenchmarkMode =>
            !EnableConsoleOutput &&
            !EnableTelemetryEnrichment &&
            !EnableMetadataInjection &&
            !EnableGovernanceChecks &&
            DisableQueueSending;

        public bool IsMinimalMode =>
            EnableConsoleOutput &&
            !EnableTelemetryEnrichment &&
            !EnableMetadataInjection &&
            !EnableGovernanceChecks;

        public bool IsDevWithTelemetry =>
            EnableConsoleOutput &&
            EnableTelemetryEnrichment &&
            EnableMetadataInjection &&
            !EnableGovernanceChecks;

        public bool IsDevWithoutTelemetry =>
            EnableConsoleOutput &&
            !EnableTelemetryEnrichment &&
            EnableMetadataInjection &&
            !EnableGovernanceChecks;

        // ============================================
        // ENVIRONMENT VARIABLE CONFIGURATION
        // ============================================

        /// <summary>
        /// Configures CerbiStream from environment variables.
        /// Call this to enable zero-code configuration across environments.
        /// </summary>
        /// <remarks>
        /// Environment variables override defaults but can be further overridden by fluent methods.
        /// </remarks>
        /// <example>
        /// <code>
        /// // Auto-configure from environment
        /// builder.Logging.AddCerbiStream(o => o.FromEnvironment());
        /// 
        /// // Environment + code overrides
        /// builder.Logging.AddCerbiStream(o => o
        ///     .FromEnvironment()
        ///     .WithGovernanceProfile("custom")); // Override env setting
        /// </code>
        /// </example>
        public CerbiStreamOptions FromEnvironment()
        {
            // Step 1: Apply mode preset if set
            var mode = CerbiStreamEnvironment.GetMode();
            if (mode != null)
            {
                _ = mode switch
                {
                    CerbiStreamMode.Development => EnableDeveloperMode(),
                    CerbiStreamMode.Production => ForProduction(),
                    CerbiStreamMode.Testing => ForTesting(),
                    CerbiStreamMode.Performance => ForPerformance(),
                    _ => this
                };
            }

            // Step 2: Apply individual overrides (these take precedence over mode)
            ApplyEnvironmentOverrides();

            return this;
        }

        /// <summary>
        /// Applies individual environment variable overrides on top of current configuration.
        /// Useful for fine-tuning after applying a preset.
        /// </summary>
        public CerbiStreamOptions ApplyEnvironmentOverrides()
        {
            // Governance
            var govEnabled = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.GOVERNANCE_ENABLED);
            if (govEnabled.HasValue) WithGovernanceChecks(govEnabled.Value);

            var govProfile = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_PROFILE);
            if (!string.IsNullOrEmpty(govProfile)) WithGovernanceProfile(govProfile);

            var govPath = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_PATH);
            if (!string.IsNullOrEmpty(govPath)) WithGovernanceConfigPath(govPath);

            var summaryEndpoint = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_SUMMARY_ENDPOINT);
            if (!string.IsNullOrEmpty(summaryEndpoint))
            {
                WithGovernanceSummary(
                    summaryEndpoint,
                    CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_SUMMARY_TENANT_ID),
                    CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_SUMMARY_API_KEY),
                    CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_SUMMARY_EMITTER_ID),
                    CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.GOVERNANCE_SUMMARY_STREAM_ID),
                    CerbiStreamEnvironment.GetInt(CerbiStreamEnvironment.GOVERNANCE_SUMMARY_FLUSH_INTERVAL_SECONDS) ?? GovernanceSummaryFlushIntervalSeconds);
            }

            // Queue
            var queueEnabled = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.QUEUE_ENABLED);
            if (queueEnabled.HasValue) WithDisableQueue(!queueEnabled.Value);

            var queueType = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.QUEUE_TYPE);
            var queueConn = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.QUEUE_CONNECTION);
            var queueName = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.QUEUE_NAME);
            if (!string.IsNullOrEmpty(queueType) && !string.IsNullOrEmpty(queueConn) && !string.IsNullOrEmpty(queueName))
            {
                WithQueue(queueType, queueConn, queueName);
            }

            var retriesEnabled = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.QUEUE_RETRIES_ENABLED);
            var retryCount = CerbiStreamEnvironment.GetInt(CerbiStreamEnvironment.QUEUE_RETRY_COUNT);
            var retryDelay = CerbiStreamEnvironment.GetInt(CerbiStreamEnvironment.QUEUE_RETRY_DELAY_MS);
            if (retriesEnabled.HasValue || retryCount.HasValue || retryDelay.HasValue)
            {
                WithQueueRetries(
                    retriesEnabled ?? EnableQueueRetries,
                    retryCount ?? QueueRetryCount,
                    retryDelay ?? QueueRetryDelayMilliseconds);
            }

            // Encryption
            var encMode = CerbiStreamEnvironment.GetEncryptionMode();
            if (encMode.HasValue) WithEncryptionMode(encMode.Value);

            var encKey = CerbiStreamEnvironment.GetEncryptionKey();
            var encIv = CerbiStreamEnvironment.GetEncryptionIV();
            if (encKey != null && encIv != null)
            {
                WithEncryptionKey(encKey, encIv);
            }
            else if (encKey != null && EncryptionMode == EncryptionType.AES256GCM)
            {
                // AES-256-GCM uses a per-message nonce; key-only configuration is valid.
                WithEncryptionKey(encKey);
            }
            else if (encKey != null && encKey.Length == 32 && EncryptionMode == EncryptionType.None)
            {
                // Convenience: 32-byte key without mode defaults callers toward AES-256-GCM when they also set mode via code.
                WithEncryptionKey(encKey);
            }

            // Console/Telemetry
            var console = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.CONSOLE_OUTPUT);
            if (console.HasValue) WithConsoleOutput(console.Value);

            var telemetryEnabled = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.TELEMETRY_ENABLED);
            if (telemetryEnabled.HasValue) WithTelemetryLogging(telemetryEnabled.Value);

            var telemetryEnrich = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.TELEMETRY_ENRICHMENT);
            if (telemetryEnrich.HasValue) WithTelemetryEnrichment(telemetryEnrich.Value);

            var metadataInject = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.METADATA_INJECTION);
            if (metadataInject.HasValue) WithMetadataInjection(metadataInject.Value);

            // File Fallback
            var fallbackEnabled = CerbiStreamEnvironment.GetBool(CerbiStreamEnvironment.FILE_FALLBACK_ENABLED);
            var primaryPath = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.FILE_PRIMARY_PATH);
            var fallbackPath = CerbiStreamEnvironment.GetString(CerbiStreamEnvironment.FILE_FALLBACK_PATH);

            if (fallbackEnabled == true && !string.IsNullOrEmpty(fallbackPath))
            {
                WithFileFallback(
                    fallbackPath,
                    primaryPath ?? "logs/log-primary.json");
            }

            return this;
        }

        /// <summary>
        /// Checks if CerbiStream should auto-configure from environment.
        /// Returns true if CERBISTREAM_MODE or any config env vars are set.
        /// </summary>
        public static bool ShouldUseEnvironmentConfig() =>
            CerbiStreamEnvironment.HasAnyConfiguration();

        /// <summary>
        /// Gets diagnostic info about which environment variables are currently set.
        /// Useful for troubleshooting configuration issues.
        /// </summary>
        public static Dictionary<string, string> GetEnvironmentDiagnostics() =>
            CerbiStreamEnvironment.GetAllSetVariables();
    }
}
