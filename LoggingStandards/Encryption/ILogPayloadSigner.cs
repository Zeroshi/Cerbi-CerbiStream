using System;

namespace CerbiStream.Encryption
{
    /// <summary>
    /// Optional signer for log batches / audit records (tamper evidence).
    /// </summary>
    public interface ILogPayloadSigner
    {
        string AlgorithmId { get; }

        byte[] Sign(ReadOnlySpan<byte> data);

        bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature);
    }
}
