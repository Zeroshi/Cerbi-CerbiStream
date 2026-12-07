using CerbiStream.Configuration;
using CerbiStream.Infrastructure;
using CerbiStream.Scoring;
using CerbiStream.Services;
using CerbiStream.Telemetry;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;

namespace CerbiStream.Logging.Configuration
{
    public class CerbiStreamLoggerAdapter : ILogger
    {
        private readonly string _categoryName;
        private readonly CerbiStreamOptions _options;
        private readonly IScoringService? _ScoringService;
        private readonly bool _writeConsole;
        private readonly bool _useAsyncConsole;
        private readonly bool _sendScoring;

        public CerbiStreamLoggerAdapter(string categoryName, CerbiStreamOptions options, IScoringService? ScoringService = null)
        {
            _categoryName = categoryName;
            _options = options;
            _ScoringService = ScoringService;
            _writeConsole = options.EnableConsoleOutput;
            _useAsyncConsole = options.EnableAsyncConsoleOutput;
            _sendScoring = ScoringService != null && !options.DisableQueueSending;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            // Fast path: console disabled and scoring inactive → do no work (including formatter).
            if (!_writeConsole && !_sendScoring)
                return;

            if (formatter is null)
                throw new ArgumentNullException(nameof(formatter));

            var message = formatter(state, exception);

            if (_writeConsole)
                ConsoleLogWriter.WriteDev(logLevel, message, _useAsyncConsole);

            if (_sendScoring)
                EnqueueScoring(logLevel, message, exception);
        }

        private void EnqueueScoring(LogLevel logLevel, string message, Exception? exception)
        {
            var logEntry = new Dictionary<string, object>(4, StringComparer.OrdinalIgnoreCase)
            {
                ["Category"] = _categoryName,
                ["LogLevel"] = ConsoleLogWriter.GetLevelName(logLevel),
                ["Message"] = message
            };
            if (exception != null)
                logEntry["Exception"] = exception.ToString();

            var logId = Guid.NewGuid().ToString("N");
            var scoringEvent = ScoringEventTransformer.Transform(logEntry, logId, _options);
            _ScoringService!.Enqueue(scoringEvent);
        }

        public void LogEvent(string message, LogLevel level, Dictionary<string, string> metadata)
        {
            if (_writeConsole)
                ConsoleLogWriter.WriteDev(level, message, _useAsyncConsole);

            EnrichWithTelemetryContext(metadata);

            if (_options.AlsoSendToTelemetry && _options.TelemetryProvider != null)
            {
                _options.TelemetryProvider.TrackEvent("LogEvent", metadata);
            }
        }

        private static void EnrichWithTelemetryContext(Dictionary<string, string> metadata)
        {
            foreach (var kvp in TelemetryContext.Snapshot())
            {
                if (!metadata.ContainsKey(kvp.Key))
                    metadata[kvp.Key] = kvp.Value?.ToString() ?? "null";
            }
        }
    }
}
