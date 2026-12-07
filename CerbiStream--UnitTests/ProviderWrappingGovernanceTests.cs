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
public class ProviderWrappingGovernanceTests
{
    [Fact(DisplayName = "AddConsole before AddCerbiStream is governed (ssn/password redacted)")]
    public void AddConsole_Before_AddCerbiStream_IsGoverned()
    {
        var capture = new CaptureLoggerProvider();
        var configPath = NewConfigPath();
        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.AddConsole();
                builder.AddProvider(capture);
                builder.AddCerbiStream(o => o.EnableDeveloperMode().WithGovernanceConfigPath(configPath));
            });

            using var sp = services.BuildServiceProvider();
            LogSample(sp);
            AssertRedacted(string.Join("\n", capture.Messages));
        }
        finally { TryDeleteConfig(configPath); }
    }

    [Fact(DisplayName = "AddConsole after AddCerbiStream is governed")]
    public void AddConsole_After_AddCerbiStream_IsGoverned()
    {
        var capture = new CaptureLoggerProvider();
        var configPath = NewConfigPath();
        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.AddCerbiStream(o => o.EnableDeveloperMode().WithGovernanceConfigPath(configPath));
                builder.AddConsole();
                builder.AddProvider(capture);
            });

            using var sp = services.BuildServiceProvider();
            LogSample(sp);
            AssertRedacted(string.Join("\n", capture.Messages));
        }
        finally { TryDeleteConfig(configPath); }
    }

    [Fact(DisplayName = "Custom ILoggerProvider is governed")]
    public void CustomProvider_IsGoverned()
    {
        var capture = new CaptureLoggerProvider();
        var configPath = NewConfigPath();
        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.AddProvider(capture);
                builder.AddCerbiStream(o => o.EnableDeveloperMode().WithGovernanceConfigPath(configPath));
            });

            using var sp = services.BuildServiceProvider();
            LogSample(sp);
            Assert.NotEmpty(capture.Messages);
            AssertRedacted(string.Join("\n", capture.Messages));
        }
        finally { TryDeleteConfig(configPath); }
    }

    [Fact(DisplayName = "WithUngovernedProvider leaves that sink unredacted while others stay governed")]
    public void UngovernedProvider_OptOut_SkipsRedactionForThatSink()
    {
        var governed = new CaptureLoggerProvider();
        var ungoverned = new UngovernedCaptureLoggerProvider();
        var configPath = NewConfigPath();
        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.AddProvider(governed);
                builder.AddProvider(ungoverned);
                builder.AddCerbiStream(o => o
                    .EnableDeveloperMode()
                    .WithGovernanceConfigPath(configPath)
                    .WithUngovernedProvider<UngovernedCaptureLoggerProvider>());
            });

            using var sp = services.BuildServiceProvider();
            LogSample(sp);

            AssertRedacted(string.Join("\n", governed.Messages));
            Assert.Contains("111-11-1111", string.Join("\n", ungoverned.Messages));
            Assert.Contains("hunter2", string.Join("\n", ungoverned.Messages));
        }
        finally { TryDeleteConfig(configPath); }
    }

    [Fact(DisplayName = "Host default console path redacts without clearing providers")]
    public void Host_DefaultProviders_RedactWithoutClearing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-host-wrap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var configPath = Path.Combine(dir, "cerbi_governance.json");
        var capture = new CaptureLoggerProvider();
        var originalOut = Console.Out;
        var consoleCapture = new StringBuilder();
        var previousEnv = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        try
        {
            // Host defaults filter Information in Production; force Development so console emits.
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
            Console.SetOut(new StringWriter(consoleCapture));

            var builder = Host.CreateApplicationBuilder();
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddCerbiStream(o => o
                .EnableDeveloperMode()
                .WithGovernanceConfigPath(configPath));
            builder.Logging.AddProvider(capture);

            var host = builder.Build();
            try
            {
                var factory = host.Services.GetRequiredService<ILoggerFactory>();
                Assert.Contains("AdapterOwningLoggerFactory", factory.GetType().Name);

                var diProviders = host.Services.GetServices<ILoggerProvider>().ToList();
                Assert.Contains(diProviders, p =>
                    p.GetType().FullName is { } name &&
                    name.Contains("ConsoleLoggerProvider", StringComparison.Ordinal));

                var logger = factory.CreateLogger("host");
                logger.LogInformation("User signup {email} {ssn}", "a@b.com", "111-11-1111");
                logger.LogInformation("Secrets {password} {token}", "hunter2", "sekret");
            }
            finally
            {
                // Dispose flushes the console logger queue into Console.Out.
                host.Dispose();
            }

            AssertRedacted(string.Join("\n", capture.Messages));

            var consoleText = consoleCapture.ToString();
            Assert.Contains("REDACTED", consoleText);
            Assert.DoesNotContain("111-11-1111", consoleText);
            Assert.DoesNotContain("hunter2", consoleText);
            Assert.DoesNotContain("sekret", consoleText);
            // Console formatters may omit raw template values; email may appear as structured arg.
            Assert.True(
                consoleText.Contains("a@b.com", StringComparison.Ordinal) ||
                consoleText.Contains("signup", StringComparison.OrdinalIgnoreCase),
                "Expected host console sink to emit the governed log line.");
        }
        finally
        {
            Console.SetOut(originalOut);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousEnv);
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }

    [Fact(DisplayName = "Wrapping does not duplicate messages to a single capture provider")]
    public void NoDoubleLogging_ToSingleCaptureProvider()
    {
        var capture = new CaptureLoggerProvider();
        var configPath = NewConfigPath();
        try
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.ClearProviders();
                builder.AddProvider(capture);
                builder.AddCerbiStream(o => o.EnableDeveloperMode().WithGovernanceConfigPath(configPath));
            });

            using var sp = services.BuildServiceProvider();
            var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("once");
            logger.LogInformation("once {ssn}", "111-11-1111");

            var only = Assert.Single(capture.Messages);
            Assert.DoesNotContain("111-11-1111", only);
            Assert.Contains("REDACTED", only);
        }
        finally { TryDeleteConfig(configPath); }
    }

    private static void LogSample(ServiceProvider sp)
    {
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("test");
        logger.LogInformation("User signup {email} {ssn}", "a@b.com", "111-11-1111");
        logger.LogInformation("Secrets {password} {token}", "hunter2", "sekret");
    }

    private static void AssertRedacted(string text)
    {
        Assert.Contains("a@b.com", text);
        Assert.Contains("REDACTED", text);
        Assert.DoesNotContain("111-11-1111", text);
        Assert.DoesNotContain("hunter2", text);
        Assert.DoesNotContain("sekret", text);
    }

    private static string NewConfigPath()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cerbi-wrap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "cerbi_governance.json");
    }

    private static void TryDeleteConfig(string configPath)
    {
        try
        {
            var dir = Path.GetDirectoryName(configPath);
            if (dir != null && Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
        catch { /* best effort */ }
    }

    private sealed class CaptureLoggerProvider : ILoggerProvider
    {
        public ConcurrentBag<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(Messages);
        public void Dispose() { }

        private sealed class CaptureLogger : ILogger
        {
            private readonly ConcurrentBag<string> _messages;
            public CaptureLogger(ConcurrentBag<string> messages) => _messages = messages;
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => _messages.Add(formatter(state, exception));
        }
    }

    private sealed class UngovernedCaptureLoggerProvider : ILoggerProvider
    {
        public ConcurrentBag<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(Messages);
        public void Dispose() { }

        private sealed class CaptureLogger : ILogger
        {
            private readonly ConcurrentBag<string> _messages;
            public CaptureLogger(ConcurrentBag<string> messages) => _messages = messages;
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => _messages.Add(formatter(state, exception));
        }
    }
}
