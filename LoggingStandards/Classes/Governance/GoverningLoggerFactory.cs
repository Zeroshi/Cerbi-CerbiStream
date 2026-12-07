using System.Collections.Generic;
using System.Linq;
using CerbiStream.Configuration;
using CerbiStream.Logging.Configuration;
using CerbiStream.Scoring;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CerbiStream.GovernanceRuntime.Governance;

/// <summary>
/// Builds a <see cref="LoggerFactory"/> whose providers are each wrapped with governance,
/// except types listed in <see cref="CerbiStreamOptions"/> ungoverned-provider opt-outs.
/// </summary>
internal static class GoverningLoggerFactory
{
    public static ILoggerFactory Create(
        IEnumerable<ILoggerProvider> providers,
        CerbiStreamOptions options,
        GovernanceRuntimeAdapter adapter,
        IScoringService? scoring,
        IOptionsMonitor<LoggerFilterOptions>? filterOptions,
        IOptions<LoggerFactoryOptions>? factoryOptions)
    {
        var raw = providers?.Where(p => p != null).ToList() ?? new List<ILoggerProvider>();
        var wrapped = new List<ILoggerProvider>(raw.Count);
        var scoringAssigned = false;

        foreach (var provider in raw)
        {
            if (provider is GovernanceLoggerProvider)
            {
                wrapped.Add(provider);
                continue;
            }

            if (options.IsUngovernedProvider(provider))
            {
                wrapped.Add(provider);
                continue;
            }

            IScoringService? scoreForThis = null;
            if (!scoringAssigned && scoring != null)
            {
                scoreForThis = scoring;
                scoringAssigned = true;
            }

            wrapped.Add(GovernanceLoggerProvider.WrapProvider(provider, adapter, options, scoreForThis));
        }

        if (wrapped.Count == 0 && options.EnableConsoleOutput)
        {
            // No host providers (e.g. bare ServiceCollection). Provide a governed console factory.
            var consoleInner = LoggerFactory.Create(b =>
            {
                b.SetMinimumLevel(LogLevel.Trace);
                b.AddConsole();
            });
            wrapped.Add(GovernanceLoggerProvider.WrapFactory(consoleInner, adapter, options, scoring, ownsInnerFactory: true));
        }

        if (filterOptions != null && factoryOptions != null)
            return new LoggerFactory(wrapped, filterOptions, factoryOptions);
        if (filterOptions != null)
            return new LoggerFactory(wrapped, filterOptions);
        return new LoggerFactory(wrapped);
    }
}
