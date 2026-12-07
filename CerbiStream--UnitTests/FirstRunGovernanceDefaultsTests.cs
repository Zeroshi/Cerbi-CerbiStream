using System;
using System.Collections.Concurrent;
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

    [Fact(DisplayName = "Governed AddCerbiStream keeps sibling console provider registrations")]
    public void GovernedRegistration_KeepsSiblingProviderRegistrations()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddCerbiStream(o => o.EnableDeveloperMode());
        });

        using var sp = services.BuildServiceProvider();
        var providers = sp.GetServices<ILoggerProvider>().ToList();

        Assert.Contains(providers, p =>
            p.GetType().FullName is { } name &&
            name.Contains("ConsoleLoggerProvider", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Provider registered after AddCerbiStream remains available in DI")]
    public void ProviderRegisteredAfter_AddCerbiStream_Remains()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddCerbiStream(o => o.EnableDeveloperMode());
            builder.AddConsole();
        });

        using var sp = services.BuildServiceProvider();
        var providers = sp.GetServices<ILoggerProvider>().ToList();

        Assert.Contains(providers, p =>
            p.GetType().FullName is { } name &&
            name.Contains("ConsoleLoggerProvider", StringComparison.Ordinal));
    }
}
