using System;
using CerbiStream.Classes.OpenTelemetry;
using CerbiStream.Interfaces;
using CerbiStream.Scoring;
using Xunit;

namespace CerbiStream.Tests;

public class FactoryRegistrationPrecedenceTests
{
    [Fact]
    public void TelemetryProviderFactory_ExplicitRegister_SurvivesAddonTryRegister()
    {
        var sentinel = new SentinelTelemetryProvider();
        TelemetryProviderFactory.Register("appinsights", () => sentinel);

        try
        {
            // Lazy discovery must not overwrite the explicit registration.
            TelemetryProviderFactory.EnsureAddonAssembliesLoaded();
            var created = TelemetryProviderFactory.CreateTelemetryProvider("appinsights");
            Assert.Same(sentinel, created);
        }
        finally
        {
            // Restore the real add-on default so later tests are not polluted by static state.
            TelemetryProviderFactory.Register("appinsights", static () => new AppInsightsTelemetryProvider());
        }
    }

    [Fact]
    public void ScoringServiceFactory_ExplicitCreate_SurvivesAzureRegister()
    {
        IScoringService? expected = new SentinelScoringService();
        var previous = ScoringServiceFactory.Create;
        ScoringServiceFactory.Create = (_, _) => expected;

        try
        {
            var created = ScoringServiceFactory.TryCreate(
                new ScoringOptions(),
                new ServiceBusOptions { ConnectionString = "localhost", QueueName = "q" });

            Assert.Same(expected, created);
        }
        finally
        {
            ScoringServiceFactory.Create = previous;
        }
    }

    private sealed class SentinelTelemetryProvider : ITelemetryProvider
    {
        public void TrackEvent(string eventName, System.Collections.Generic.Dictionary<string, string> properties) { }
        public void TrackException(Exception exception, System.Collections.Generic.Dictionary<string, string> properties) { }
        public void TrackDependency(string dependencyName, string command, TimeSpan duration, bool success) { }
    }

    private sealed class SentinelScoringService : IScoringService
    {
        public void Enqueue(CerbiShield.Contracts.Scoring.ScoringEventDto ev) { }
        public System.Threading.Tasks.Task FlushAndDisposeAsync() => System.Threading.Tasks.Task.CompletedTask;
        public void Dispose() { }
        public System.Threading.Tasks.ValueTask DisposeAsync() => System.Threading.Tasks.ValueTask.CompletedTask;
    }
}
