using System;
using System.IO;
using System.Linq;
using System.Threading;
using CerbiStream.Configuration;
using CerbiStream.Logging.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CerbiStream.Tests;

[Collection("ConsoleIsolation")]
public class GovernedFileFallbackTests
{
    [Fact(DisplayName = "Governed AddCerbiStream still registers FileFallbackProvider in DI")]
    public void Governance_WithFileFallback_RegistersProvider()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-ff-sib-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var primary = Path.Combine(dir, "primary.json");
        var fallback = Path.Combine(dir, "fallback.json");
        var configPath = Path.Combine(dir, "cerbi_governance.json");

        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddCerbiStream(o => o
                .EnableDeveloperMode()
                .WithGovernanceConfigPath(configPath)
                .WithFileFallback(fallback, primary)));

            using var sp = services.BuildServiceProvider();
            var providers = sp.GetServices<ILoggerProvider>().ToList();

            Assert.Contains(providers, p => p.GetType().Name.Contains("FileFallback", StringComparison.Ordinal));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }

    [Fact(DisplayName = "File fallback behind governance writes redacted messages")]
    public void Governance_WithFileFallback_RedactsForbiddenFieldsInFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-ff-redact-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var primary = Path.Combine(dir, "primary.json");
        var fallback = Path.Combine(dir, "fallback.json");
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
                    .WithFileFallback(fallback, primary));
            });

            using (var sp = services.BuildServiceProvider())
            {
                var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("filefallback");
                logger.LogInformation("User signup {email} {ssn}", "a@b.com", "111-11-1111");
                logger.LogInformation("Secrets {password} {token}", "hunter2", "sekret");
            }

            Thread.Sleep(50);

            Assert.True(File.Exists(primary) || File.Exists(fallback), "Expected file fallback to write a log file.");
            var text = File.Exists(primary) ? File.ReadAllText(primary) : File.ReadAllText(fallback);

            Assert.Contains("a@b.com", text);
            Assert.Contains("REDACTED", text);
            Assert.DoesNotContain("111-11-1111", text);
            Assert.DoesNotContain("hunter2", text);
            Assert.DoesNotContain("sekret", text);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }

    [Fact(DisplayName = "Without governance, FileFallbackProvider remains a normal host provider")]
    public void WithoutGovernance_FileFallback_RegistersAsProvider()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-ff-plain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var primary = Path.Combine(dir, "primary.json");
        var fallback = Path.Combine(dir, "fallback.json");

        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddCerbiStream(o => o
                .EnableDevModeMinimal()
                .WithFileFallback(fallback, primary)));

            using var sp = services.BuildServiceProvider();
            var providers = sp.GetServices<ILoggerProvider>().ToList();

            Assert.Contains(providers, p => p.GetType().Name.Contains("FileFallback", StringComparison.Ordinal));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }
}
