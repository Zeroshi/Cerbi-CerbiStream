using CerbiStream.Infrastructure;
using CerbiStream.Logging.Configuration;
using CerbiStream.Scoring;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Threading;

namespace CerbiStream.Configuration
{
    public class CerbiStreamLoggerProvider : ILoggerProvider
    {
        private readonly CerbiStreamOptions _options;
        private readonly IScoringService? _ScoringService;
        private readonly ConcurrentDictionary<string, CerbiStreamLoggerAdapter> _loggers = new();
        private readonly bool _ownsAsyncConsole;
        private int _disposed;

        public CerbiStreamLoggerProvider(CerbiStreamOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _ownsAsyncConsole = _options.EnableAsyncConsoleOutput;
            if (_ownsAsyncConsole)
                ConsoleLogWriter.AddRef();

            // Create scoring only when queue sending is enabled, a real Service Bus connection
            // string was supplied, and CerbiStream.Azure (or another factory registrant) is present.
            // Default placeholder hosts (e.g. "localhost") must not spin up a flusher.
            var hasServiceBus = !_options.DisableQueueSending
                && !string.IsNullOrWhiteSpace(_options.QueueHost)
                && _options.QueueHost.IndexOf("Endpoint=", StringComparison.OrdinalIgnoreCase) >= 0
                && _options.QueueHost.IndexOf("sb://", StringComparison.OrdinalIgnoreCase) >= 0;

            if (hasServiceBus)
            {
                var shippingOptions = new ScoringOptions
                {
                    Enabled = true,
                    LicenseAllowsScoring = true
                };
                var sbOptions = new ServiceBusOptions
                {
                    ConnectionString = _options.QueueHost,
                    QueueName = _options.QueueName ?? "cerbishield.log-scoring"
                };
                _ScoringService = ScoringServiceFactory.TryCreate(shippingOptions, sbOptions);
            }
        }

        public ILogger CreateLogger(string categoryName)
        {
            return _loggers.GetOrAdd(categoryName, name => new CerbiStreamLoggerAdapter(name, _options, _ScoringService));
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            _loggers.Clear();
            _ScoringService?.Dispose();

            // Drain the shared async console dispatcher when this provider enabled it.
            if (_ownsAsyncConsole)
                ConsoleLogWriter.Release();
        }
    }
}
