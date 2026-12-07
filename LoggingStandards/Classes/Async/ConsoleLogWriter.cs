using System;
using System.Threading;

namespace CerbiStream.Infrastructure
{
    /// <summary>
    /// Shared console sink used by the plain MEL adapter. Avoids an extra composite
    /// string allocation on the sync path by writing the prefix and message in parts.
    /// </summary>
    internal static class ConsoleLogWriter
    {
        private static readonly string[] LevelNames =
        {
            "Trace", "Debug", "Information", "Warning", "Error", "Critical", "None"
        };

        private static AsyncConsoleDispatcher? _dispatcher;
        private static int _asyncEnabled;

        public static void EnableAsync(bool enabled = true, int capacity = 8192)
        {
            if (enabled)
            {
                if (Interlocked.Exchange(ref _asyncEnabled, 1) == 0)
                    _dispatcher = new AsyncConsoleDispatcher(capacity);
            }
            else
            {
                if (Interlocked.Exchange(ref _asyncEnabled, 0) == 1)
                {
                    _dispatcher?.Dispose();
                    _dispatcher = null;
                }
            }
        }

        public static string GetLevelName(Microsoft.Extensions.Logging.LogLevel level)
        {
            var index = (int)level;
            return (uint)index < (uint)LevelNames.Length ? LevelNames[index] : level.ToString();
        }

        /// <summary>
        /// Writes the historical DevMinimal format: "[Dev] {level}: {message}".
        /// </summary>
        public static void WriteDev(Microsoft.Extensions.Logging.LogLevel level, string message)
        {
            if (Volatile.Read(ref _asyncEnabled) == 1 && _dispatcher != null)
            {
                _dispatcher.Enqueue(string.Concat("[Dev] ", GetLevelName(level), ": ", message));
                return;
            }

            var stdout = Console.Out;
            stdout.Write("[Dev] ");
            stdout.Write(GetLevelName(level));
            stdout.Write(": ");
            stdout.WriteLine(message);
        }
    }
}
