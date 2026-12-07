using System;
using System.Text;
using System.Text.Json;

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

        /// <summary>
        /// True when this signer can produce signatures on the current runtime/OS.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// Wraps a payload string into a signed transport record.
        /// Default implementation emits a small JSON envelope; specialized signers may override.
        /// </summary>
        string WrapSignedPayload(string payload)
        {
            payload ??= string.Empty;
            var signature = Sign(Encoding.UTF8.GetBytes(payload));
            return JsonSerializer.Serialize(new
            {
                v = 1,
                alg = AlgorithmId,
                payload,
                sig = Convert.ToBase64String(signature)
            });
        }
    }
}
