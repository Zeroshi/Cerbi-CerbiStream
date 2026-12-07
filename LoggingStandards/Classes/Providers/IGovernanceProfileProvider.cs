namespace CerbiStream.GovernanceRuntime.Providers;

/// <summary>
/// Optional hook for hosts that want to expose the active governance profile name.
/// </summary>
public interface IGovernanceProfileProvider
{
    /// <summary>Returns the active governance profile name.</summary>
    string GetActiveProfileName();

    string AppName { get; }
}
