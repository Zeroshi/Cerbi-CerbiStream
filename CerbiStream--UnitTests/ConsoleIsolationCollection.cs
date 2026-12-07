using Xunit;

namespace CerbiStream.Tests
{
    /// <summary>
    /// Serializes tests that redirect process-wide Console.Out so they cannot
    /// interleave with each other or with GeneratedProfileRoundTripTests.
    /// </summary>
    [CollectionDefinition("ConsoleIsolation", DisableParallelization = true)]
    public class ConsoleIsolationCollection
    {
    }
}
