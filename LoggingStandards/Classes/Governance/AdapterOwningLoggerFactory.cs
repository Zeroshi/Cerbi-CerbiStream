using System;
using CerbiStream.Configuration;
using CerbiStream.Logging.Configuration;
using CerbiStream.Scoring;
using Microsoft.Extensions.Logging;

namespace CerbiStream.GovernanceRuntime.Governance;

/// <summary>
/// Forwards to an inner <see cref="ILoggerFactory"/>, wraps providers added later via
/// <see cref="AddProvider"/>, and disposes the shared governance adapter with the factory.
/// </summary>
internal sealed class AdapterOwningLoggerFactory : ILoggerFactory
{
    private readonly ILoggerFactory _inner;
    private readonly GovernanceRuntimeAdapter _adapter;
    private readonly CerbiStreamOptions _options;
    private readonly IScoringService? _scoring;
    private bool _disposed;

    public AdapterOwningLoggerFactory(
        ILoggerFactory inner,
        GovernanceRuntimeAdapter adapter,
        CerbiStreamOptions options,
        IScoringService? scoring)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _scoring = scoring;
    }

    public void AddProvider(ILoggerProvider provider)
    {
        if (provider is null) throw new ArgumentNullException(nameof(provider));
        if (provider is GovernanceLoggerProvider || _options.IsUngovernedProvider(provider))
        {
            _inner.AddProvider(provider);
            return;
        }

        // Late-registered providers (after AddCerbiStream) still get governance.
        // Scoring stays on the first wrapped provider created at factory build time.
        _inner.AddProvider(GovernanceLoggerProvider.WrapProvider(provider, _adapter, _options, scoring: null));
    }

    public ILogger CreateLogger(string categoryName) => _inner.CreateLogger(categoryName);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _inner.Dispose();
        _adapter.Dispose();
    }
}
