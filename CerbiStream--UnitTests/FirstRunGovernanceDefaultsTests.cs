using System;
using System.IO;
using System.Linq;
using System.Text;
using CerbiStream.Configuration;
using CerbiStream.Logging.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CerbiStream.Tests;

[Collection("ConsoleIsolation")]
public class FirstRunGovernanceDefaultsTests
{
    [Fact(DisplayName = "AddCerbiStream() on Host redacts default forbidden fields to console")]
    public void Host_ZeroConfig_RedactsForbiddenFields()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-firstrun-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var configPath = Path.Combine(dir, "cerbi_governance.json");
        var originalOut = Console.Out;
        var capture = new StringBuilder();

        try
        {
            Console.SetOut(new StringWriter(capture));

            var builder = Host.CreateApplicationBuilder();
            builder.Logging.AddCerbiStream(o => o
                .EnableDeveloperMode()
                .WithGovernanceConfigPath(configPath));

            using var host = builder.Build();
            var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("firstrun");

            logger.LogInformation("User signup {email} {ssn}", "a@b.com", "111-11-1111");
            logger.LogInformation("Secrets {password} {token}", "hunter2", "sekret");

            // Dispose flushes the governed console provider.
            host.Dispose();

            var text = capture.ToString();
            Assert.Contains("a@b.com", text);
            Assert.DoesNotContain("111-11-1111", text);
            Assert.DoesNotContain("hunter2", text);
            Assert.DoesNotContain("sekret", text);
            Assert.Contains("REDACTED", text);
            Assert.True(File.Exists(configPath));
        }
        finally
        {
            Console.SetOut(originalOut);
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }

    [Fact(DisplayName = "Governed AddCerbiStream clears sibling providers that would bypass redaction")]
    public void GovernedRegistration_ClearsSiblingProviders()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddCerbiStream(o => o.EnableDeveloperMode());
        });

        using var sp = services.BuildServiceProvider();
        var providers = sp.GetServices<ILoggerProvider>().ToList();

        Assert.Contains(providers, p => p.GetType().Name.Contains("Governance", StringComparison.Ordinal));
        Assert.DoesNotContain(providers, p =>
            p.GetType().FullName is { } name &&
            name.Contains("ConsoleLoggerProvider", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Developer mode without explicit inner factory wires a console inner factory")]
    public void DeveloperMode_DefaultsInnerFactory()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddCerbiStream(o => o.EnableDeveloperMode()));
        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<CerbiStreamOptions>();
        Assert.NotNull(options.InnerFactoryProvider);
    }

    [Fact(DisplayName = "ForProduction without sinks emits actionable stderr guidance")]
    public void ForProduction_WithoutInnerSinks_WritesGuidance()
    {
        var originalErr = Console.Error;
        var capture = new StringBuilder();
        Console.SetError(new StringWriter(capture));
        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddCerbiStream(o => o.ForProduction()));
            using var sp = services.BuildServiceProvider();
            _ = sp.GetServices<ILoggerProvider>().ToList();

            Assert.Contains("WithInnerFactoryProvider", capture.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetError(originalErr);
        }
    }
}
