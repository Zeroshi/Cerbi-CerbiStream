using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace CerbiStream.Infrastructure
{
    public class AsyncConsoleDispatcher : IDisposable
    {
        private readonly Channel<string> _channel;
        private readonly Task _worker;
        private readonly CancellationTokenSource _cts = new();
        private int _disposed;

        public AsyncConsoleDispatcher(int capacity = 8192)
        {
            _channel = Channel.CreateBounded<string>(new BoundedChannelOptions(capacity)
            {
                SingleReader = true,
                SingleWriter = false,
                // Wait only affects WriteAsync. TryWrite still returns false when full,
                // so Enqueue falls back to a synchronous WriteLine instead of dropping.
                FullMode = BoundedChannelFullMode.Wait
            });

            _worker = Task.Run(ProcessAsync);
        }

        public void Enqueue(string message)
        {
            if (_channel.Writer.TryWrite(message))
                return;

            try
            {
                Console.WriteLine(message);
            }
            catch
            {
                // Swallow write errors to avoid surfacing console failures to callers.
            }
        }

        private async Task ProcessAsync()
        {
            try
            {
                await foreach (var msg in _channel.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
                {
                    try
                    {
                        await Console.Out.WriteLineAsync(msg).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Ignore console failures on the background writer.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on forced shutdown after a timed-out drain.
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            // Complete first so the worker drains remaining items, then wait.
            _channel.Writer.TryComplete();
            try
            {
                if (!_worker.Wait(TimeSpan.FromSeconds(15)))
                    _cts.Cancel();
            }
            catch
            {
                try { _cts.Cancel(); } catch { }
            }

            _cts.Dispose();
        }
    }
}
