using CerbiStream.Logging.Configuration;
using CerbiStream.Scoring;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;

namespace CerbiStream.Configuration
{
    public class CerbiStreamLoggerProvider : ILoggerProvider
    {
        private readonly CerbiStreamOptions _options;
        private readonly IScoringService? _ScoringService;
        private readonly ConcurrentDictionary<string, CerbiStreamLoggerAdapter> _loggers = new();

        public CerbiStreamLoggerProvider(CerbiStreamOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));

            // Create ScoringService only when queue sending is enabled and a real Service Bus
            // connection string was supplied. Default placeholder hosts (e.g. "localhost") must
            // not spin up a flusher or emit "dropping N events" noise.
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
                _ScoringService = new ScoringService(shippingOptions, sbOptions);
            }
        }

        public ILogger CreateLogger(string categoryName)
        {
            return _loggers.GetOrAdd(categoryName, name => new CerbiStreamLoggerAdapter(name, _options, _ScoringService));
        }

        public void Dispose()
        {
            _loggers.Clear();
            _ScoringService?.Dispose();
        }
    }
}
