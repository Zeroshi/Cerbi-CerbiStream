using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CerbiStream.Configuration;
using CerbiStream.GovernanceRuntime.Governance;
using CerbiStream.Logging.Configuration;
using CerbiStream.Azure.Scoring;
using CerbiStream.Scoring;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CerbiStream.Tests;

[Collection("ConsoleIsolation")]
public class GeneratedProfileRoundTripTests
{
    [Fact(DisplayName = "AddCerbiStream generates a canonical profile the runtime accepts")]
    public void GeneratedProfile_RoundTripsThroughRuntimeWithoutThrowing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-gen-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var configPath = Path.Combine(dir, "cerbi_governance.json");

        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.AddCerbiStream(o => o
                    .EnableDeveloperMode()
                    .WithGovernanceConfigPath(configPath)
                    .WithInnerFactoryProvider(() => LoggerFactory.Create(b => { })));
            });

            using var sp = services.BuildServiceProvider();
            Assert.True(File.Exists(configPath), "Expected AddCerbiStream to auto-create the governance profile.");

            var json = File.ReadAllText(configPath);
            Assert.DoesNotContain("LoggingProfiles", json);
            Assert.Contains("\"name\"", json);
            Assert.Contains("\"appName\"", json);
            Assert.Contains("\"version\"", json);
            Assert.Contains("\"fieldSeverities\"", json);
            Assert.Contains("\"disallowedFields\"", json);

            // Mixed legacy root Version + LoggingProfiles must still be rejected by the runtime package.
            // The generated file must not be that shape.
            Assert.DoesNotContain("\"Version\": \"1.0\"", json);

            var sink = new CaptureFactory();
            var adapter = new GovernanceRuntimeAdapter("default", configPath);
            using var provider = new GovernanceLoggerProvider(sink, adapter);
            var logger = provider.CreateLogger("roundtrip");

            var exception = Record.Exception(() =>
                logger.LogInformation("user {User} ssn {ssn} pw {password}", "bob", "123-45-6789", "hunter2"));

            Assert.Null(exception);
            Assert.Equal("***REDACTED***", sink.State["ssn"]);
            Assert.Equal("***REDACTED***", sink.State["password"]);
            Assert.DoesNotContain("123-45-6789", sink.Message);
            Assert.DoesNotContain("hunter2", sink.Message);
            Assert.Contains("REDACTED", sink.Message);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }

    [Fact(DisplayName = "Governance/profile failures never throw out of a log call")]
    public void GovernanceFailure_DoesNotThrowFromLogCall()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-failsafe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var configPath = Path.Combine(dir, "bad_governance.json");

        // Legacy mixed format rejected by Cerbi.Governance.Runtime FileGovernanceSource.
        File.WriteAllText(configPath, """
            {
              "Version": "1.0",
              "LoggingProfiles": {
                "default": {
                  "DisallowedFields": ["ssn"],
                  "FieldSeverities": {}
                }
              }
            }
            """);

        try
        {
            var sink = new CaptureFactory();
            var adapter = new GovernanceRuntimeAdapter("default", configPath);
            using var provider = new GovernanceLoggerProvider(sink, adapter);
            var logger = provider.CreateLogger("failsafe");

            var exception = Record.Exception(() =>
                logger.LogInformation("ssn {ssn}", "123-45-6789"));

            Assert.Null(exception);
            Assert.Equal("ssn 123-45-6789", sink.Message);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }

    [Fact(DisplayName = "Dev/minimal mode does not create ScoringService without Service Bus config")]
    public void DevModes_DoNotCreateScoringServiceWithoutServiceBus()
    {
        foreach (var configure in new Action<CerbiStreamOptions>[]
                 {
                     o => o.EnableDeveloperMode(),
                     o => o.EnableDevModeMinimal()
                 })
        {
            var options = new CerbiStreamOptions();
            configure(options);
            Assert.True(options.DisableQueueSending);

            using var provider = new CerbiStreamLoggerProvider(options);
            var field = typeof(CerbiStreamLoggerProvider)
                .GetField("_ScoringService", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            Assert.Null(field!.GetValue(provider));
        }
    }

    [Fact(DisplayName = "ScoringService stays quiet when Service Bus is not configured")]
    public void ScoringService_Unconfigured_DoesNotEnqueueOrLogDrops()
    {
        var originalOut = Console.Out;
        var capture = new StringBuilder();
        Console.SetOut(new StringWriter(capture));
        try
        {
            using var scoring = new ScoringService(
                new ScoringOptions { Enabled = true, LicenseAllowsScoring = true, FlushIntervalSeconds = 1, BatchSize = 10 },
                new ServiceBusOptions { ConnectionString = "localhost", QueueName = "logs-queue" });

            for (var i = 0; i < 150; i++)
                scoring.Enqueue(new CerbiShield.Contracts.Scoring.ScoringEventDto { LogId = Guid.NewGuid().ToString("N") });

            // Give any accidental worker a moment; it should not be running.
            System.Threading.Thread.Sleep(50);
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        var text = capture.ToString();
        Assert.DoesNotContain("Service Bus sender not configured", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Service Bus not configured", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("dropping 100 events", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("dropping 150 events", text, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class CaptureFactory : ILoggerFactory, ILogger
    {
        public System.Collections.Generic.Dictionary<string, object> State { get; private set; } = new();
        public string Message { get; private set; } = "";

        public ILogger CreateLogger(string categoryName) => this;
        public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (state is System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, object>> kvs)
                State = kvs.ToDictionary(k => k.Key, v => v.Value, StringComparer.OrdinalIgnoreCase);
            Message = formatter(state, exception);
        }
    }
}
