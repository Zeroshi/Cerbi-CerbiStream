using System;
using System.IO;
using System.Text;
using System.Threading;
using CerbiStream.Configuration;
using CerbiStream.Logging.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CerbiStream.Tests
{
    [Collection("ConsoleIsolation")]
    public class CerbiStreamLoggerHotPathTests
    {
        [Fact(DisplayName = "DevMinimal still writes [Dev] prefixed console lines")]
        public void DevMinimal_WritesDevPrefixedConsole()
        {
            var original = Console.Out;
            var capture = new StringWriter();
            Console.SetOut(capture);
            try
            {
                var options = new CerbiStreamOptions().EnableDevModeMinimal();
                var logger = new CerbiStreamLoggerAdapter("HotPath", options);
                logger.Log(LogLevel.Information, default, "payload", null, (s, e) => "hello-world");

                var text = capture.ToString();
                Assert.Contains("[Dev] Information: hello-world", text);
            }
            finally
            {
                Console.SetOut(original);
            }
        }

        [Fact(DisplayName = "Console output disabled skips WriteLine entirely")]
        public void ConsoleDisabled_DoesNotWrite()
        {
            var original = Console.Out;
            var capture = new CountingWriter();
            Console.SetOut(capture);
            try
            {
                var options = new CerbiStreamOptions().ForPerformance();
                var logger = new CerbiStreamLoggerAdapter("HotPath", options);
                for (var i = 0; i < 50; i++)
                    logger.Log(LogLevel.Information, default, i, null, (s, e) => $"msg-{s}");

                Assert.Equal(0, capture.Lines);
            }
            finally
            {
                Console.SetOut(original);
            }
        }

        [Fact(DisplayName = "Disabled console + disabled scoring skips formatter")]
        public void NoConsoleNoScoring_SkipsFormatter()
        {
            var options = new CerbiStreamOptions().ForPerformance();
            var logger = new CerbiStreamLoggerAdapter("HotPath", options);
            var calls = 0;

            logger.Log(LogLevel.Information, default, "state", null, (s, e) =>
            {
                Interlocked.Increment(ref calls);
                return "should-not-run";
            });

            Assert.Equal(0, calls);
        }

        [Fact(DisplayName = "EnableDevModeMinimal disables queue/scoring attempts")]
        public void DevMinimal_DisablesQueue()
        {
            var options = new CerbiStreamOptions().EnableDevModeMinimal();
            Assert.True(options.DisableQueueSending);
            Assert.True(options.EnableConsoleOutput);
            Assert.False(options.EnableGovernanceChecks);

            using var provider = new CerbiStreamLoggerProvider(options);
            var field = typeof(CerbiStreamLoggerProvider)
                .GetField("_ScoringService", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(field);
            Assert.Null(field!.GetValue(provider));
        }

        [Fact(DisplayName = "Legacy QueueType console branch is gone when console disabled")]
        public void ProductionConsoleOff_DoesNotEmitQueueTypePrefix()
        {
            var original = Console.Out;
            var capture = new StringWriter();
            Console.SetOut(capture);
            try
            {
                var options = new CerbiStreamOptions()
                    .WithConsoleOutput(false)
                    .WithDisableQueue(true)
                    .WithGovernanceChecks(false);
                var logger = new CerbiStreamLoggerAdapter("HotPath", options);
                logger.Log(LogLevel.Warning, default, "x", null, (s, e) => "warn-msg");

                Assert.Equal(string.Empty, capture.ToString());
            }
            finally
            {
                Console.SetOut(original);
            }
        }

        [Fact(DisplayName = "Async console option is honored per adapter without forcing sync peers async")]
        public void AsyncFlag_IsPerAdapter()
        {
            var original = Console.Out;
            var capture = new StringWriter();
            Console.SetOut(capture);
            try
            {
                using var syncProvider = new CerbiStreamLoggerProvider(new CerbiStreamOptions().EnableDevModeMinimal());
                using var asyncProvider = new CerbiStreamLoggerProvider(
                    new CerbiStreamOptions().EnableDevModeMinimal().WithAsyncConsoleOutput(true));

                var syncLogger = syncProvider.CreateLogger("Sync");
                var asyncLogger = asyncProvider.CreateLogger("Async");

                syncLogger.Log(LogLevel.Information, default, "s", null, (_, _) => "sync-line");
                asyncLogger.Log(LogLevel.Information, default, "a", null, (_, _) => "async-line");

                // Sync path writes immediately.
                Assert.Contains("[Dev] Information: sync-line", capture.ToString());
            }
            finally
            {
                Console.SetOut(original);
            }
        }

        private sealed class CountingWriter : TextWriter
        {
            private long _lines;
            public long Lines => Interlocked.Read(ref _lines);
            public override Encoding Encoding => Encoding.UTF8;
            public override void Write(char value) { }
            public override void Write(string? value)
            {
                if (value != null && value.IndexOf('\n') >= 0)
                    Interlocked.Increment(ref _lines);
            }
            public override void WriteLine(string? value) => Interlocked.Increment(ref _lines);
            public override void Write(char[] buffer, int index, int count)
            {
                var s = new string(buffer, index, count);
                if (s.IndexOf('\n') >= 0)
                    Interlocked.Increment(ref _lines);
            }
        }
    }
}
