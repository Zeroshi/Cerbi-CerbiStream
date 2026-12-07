using System;

namespace CerbiStream.Encryption
{
    /// <summary>
    /// Optional key-encapsulation / wrap provider used by envelope encryption.
    /// Implementations live in core (none) or <c>CerbiStream.PostQuantum</c> (hybrid KEM).
    /// </summary>
    public interface IKeyEncapsulation
    {
        /// <summary>Algorithm id written to the envelope <c>kw</c> field.</summary>
        string AlgorithmId { get; }

        /// <summary>True when the preferred PQ algorithm is available on this runtime/OS.</summary>
        bool IsPostQuantumAvailable { get; }

        /// <summary>
        /// Non-secret diagnostic when PQ is unavailable and classical fallback is used.
        /// Null when operating as configured without fallback.
        /// </summary>
        string? FallbackDiagnostic { get; }

        /// <summary>
        /// Wrap a data-encryption key. Populates envelope key-wrap fields.
        /// Must not throw in ways that break logging; callers may catch and fall back.
        /// </summary>
        KeyWrapResult Wrap(ReadOnlySpan<byte> dataEncryptionKey);

        /// <summary>Unwrap a data-encryption key from envelope fields.</summary>
        byte[] Unwrap(CryptoEnvelope envelope);
    }

    public sealed class KeyWrapResult
    {
        public required string AlgorithmId { get; init; }
        public required byte[] WrappedKey { get; init; }
        public required byte[] WrapNonce { get; init; }
        public required byte[] WrapTag { get; init; }
        public byte[]? ClassicEphemeralPublicKey { get; init; }
        public byte[]? KemCiphertext { get; init; }
        public string? Diagnostic { get; init; }
    }
}
