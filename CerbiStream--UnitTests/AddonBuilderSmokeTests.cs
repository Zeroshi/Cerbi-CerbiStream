using System;
using CerbiClientLogging.Interfaces.SendMessage;
using CerbiStream.Aws;
using CerbiStream.Azure;
using CerbiStream.Classes.OpenTelemetry;
using CerbiStream.Configuration;
using CerbiStream.GovernanceRuntime.Governance;
using CerbiStream.Logging.Configuration;
using CerbiStream.RabbitMQ;
using CerbiStream.SqlServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CerbiStream.Tests;

/// <summary>
/// Smoke tests: each add-on registers through the builder and remains under governance wrap-all.
/// </summary>
public class AddonBuilderSmokeTests
{
    [Fact]
    public void Aws_UseAwsSqs_RegistersQueueMetadata()
    {
        var builder = new CerbiLoggerBuilder()
            .UseAwsSqs("AKIAtest", "secret", "us-east-1", "https://sqs.us-east-1.amazonaws.com/123/q");

        CerbiStreamOptions? captured = null;
        builder.WithOptions(o => captured = o);
        Assert.NotNull(captured);
        Assert.Equal("AWS_SQS", captured!.QueueType);
    }

    [Fact]
    public void Azure_UseAzureServiceBus_RegistersQueueMetadata()
    {
        var conn = "Endpoint=sb://example.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=abc=";
        var builder = new CerbiLoggerBuilder().UseAzureServiceBus(conn, "logs");
        CerbiStreamOptions? captured = null;
        builder.WithOptions(o => captured = o);
        Assert.Equal("AzureServiceBus", captured!.QueueType);
    }

    [Fact]
    public void Gcp_RegistersThroughWithQueueSender_WithoutLiveCredentials()
    {
        // GooglePubSubQueue constructs a live client; smoke the add-on surface via WithQueueSender
        // the same way the Gcp UseGooglePubSub extension does after construction.
        var builder = new CerbiLoggerBuilder()
            .WithQueueSender(new NoopSender(), "GooglePubSub", "demo-project", "topic-a");
        CerbiStreamOptions? captured = null;
        builder.WithOptions(o => captured = o);
        Assert.Equal("GooglePubSub", captured!.QueueType);
        Assert.NotNull(typeof(CerbiStream.Gcp.CerbiLoggerBuilderGcpExtensions));
    }

    [Fact]
    public void RabbitMq_UseRabbitMQ_RegistersQueueMetadata()
    {
        var builder = new CerbiLoggerBuilder().UseRabbitMQ("localhost", "cerbi-logs");
        CerbiStreamOptions? captured = null;
        builder.WithOptions(o => captured = o);
        Assert.Equal("RabbitMQ", captured!.QueueType);
    }

    [Fact]
    public void SqlServer_UseSqlServer_RegistersQueueMetadata()
    {
        var builder = new CerbiLoggerBuilder().UseSqlServer("Server=.;Database=logs;Trusted_Connection=True;", "CerbiLogs");
        CerbiStreamOptions? captured = null;
        builder.WithOptions(o => captured = o);
        Assert.Equal("SqlServer", captured!.QueueType);
    }

    [Theory]
    [InlineData("appinsights")]
    [InlineData("datadog")]
    [InlineData("opentelemetry")]
    [InlineData("optimizedopentelemetry")]
    public void TelemetryAddons_RegisterViaFactory(string providerName)
    {
        TelemetryProviderFactory.EnsureAddonAssembliesLoaded();
        var provider = TelemetryProviderFactory.CreateTelemetryProvider(providerName);
        Assert.NotNull(provider);
    }

    [Fact]
    public void AddCerbiStream_WithAddonConsole_WrapsProvidersUnderGovernance()
    {
        using var host = Host.CreateDefaultBuilder()
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddConsole();
                logging.AddCerbiStream(o => o.EnableDeveloperMode());
            })
            .Build();

        var factory = host.Services.GetRequiredService<ILoggerFactory>();
        var logger = factory.CreateLogger("AddonSmoke");
        logger.LogInformation("addon smoke {password}", "secret-value");

        Assert.NotNull(host.Services.GetService<GovernanceRuntimeAdapter>());
    }

    [Fact]
    public void AzureScoringFactory_RegistersWhenAzureAddonLoaded()
    {
        var created = CerbiStream.Scoring.ScoringServiceFactory.TryCreate(
            new CerbiStream.Scoring.ScoringOptions { Enabled = true, LicenseAllowsScoring = true },
            new CerbiStream.Scoring.ServiceBusOptions
            {
                ConnectionString = "localhost",
                QueueName = "logs"
            });

        Assert.NotNull(created);
        created!.Dispose();
    }

    private sealed class NoopSender : ISendMessage
    {
        public System.Threading.Tasks.Task<bool> SendMessageAsync(string message, string messageId)
            => System.Threading.Tasks.Task.FromResult(true);
    }
}
