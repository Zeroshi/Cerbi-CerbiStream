using System;
using System.Threading;

namespace CerbiStream.Infrastructure
{
    /// <summary>
    /// Shared console sink used by the plain MEL adapter.
    /// Async vs sync is chosen per call from the adapter's options so one registration
    /// cannot force every provider onto the async dispatcher.
    /// </summary>
    internal static class ConsoleLogWriter
    {
        private static readonly string[] LevelNames =
        {
            "Trace", "Debug", "Information", "Warning", "Error", "Critical", "None"
        };

        private static readonly object Gate = new();
        private static AsyncConsoleDispatcher? _dispatcher;
        private static int _refCount;

        /// <summary>
        /// Increments the shared async-dispatcher refcount (creates on first use).
        /// Pair with <see cref="Release"/> from provider disposal.
        /// </summary>
        public static void AddRef(int capacity = 8192)
        {
            lock (Gate)
            {
                if (_refCount++ == 0)
                    Volatile.Write(ref _dispatcher, new AsyncConsoleDispatcher(capacity));
            }
        }

        /// <summary>
        /// Decrements the shared async-dispatcher refcount and drains on last release.
        /// </summary>
        public static void Release()
        {
            AsyncConsoleDispatcher? toDispose = null;
            lock (Gate)
            {
                if (_refCount <= 0)
                    return;

                if (--_refCount == 0)
                {
                    toDispose = _dispatcher;
                    Volatile.Write(ref _dispatcher, null);
                }
            }

            toDispose?.Dispose();
        }

        public static string GetLevelName(Microsoft.Extensions.Logging.LogLevel level)
        {
            var index = (int)level;
            return (uint)index < (uint)LevelNames.Length ? LevelNames[index] : level.ToString();
        }

        /// <summary>
        /// Writes the historical DevMinimal format: "[Dev] {level}: {message}".
        /// Uses a single WriteLine so concurrent callers cannot interleave one event.
        /// </summary>
        public static void WriteDev(Microsoft.Extensions.Logging.LogLevel level, string message, bool useAsync)
        {
            var line = string.Concat("[Dev] ", GetLevelName(level), ": ", message);
            if (useAsync)
            {
                var dispatcher = Volatile.Read(ref _dispatcher);
                if (dispatcher != null)
                {
                    dispatcher.Enqueue(line);
                    return;
                }
            }

            Console.WriteLine(line);
        }
    }
}
