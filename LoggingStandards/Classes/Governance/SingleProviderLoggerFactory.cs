using System;
using Microsoft.Extensions.Logging;

namespace CerbiStream.GovernanceRuntime.Governance;

/// <summary>
/// Minimal <see cref="ILoggerFactory"/> that exposes a single <see cref="ILoggerProvider"/>.
/// Used so <see cref="GovernanceLoggerProvider"/> can wrap one host provider at a time.
/// </summary>
internal sealed class SingleProviderLoggerFactory : ILoggerFactory
{
    private readonly ILoggerProvider _provider;

    public SingleProviderLoggerFactory(ILoggerProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public void AddProvider(ILoggerProvider provider) =>
        throw new NotSupportedException("SingleProviderLoggerFactory already has its provider.");

    public ILogger CreateLogger(string categoryName) => _provider.CreateLogger(categoryName);

    public void Dispose() => _provider.Dispose();
}
