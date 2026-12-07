using CerbiStream.Encryption;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CerbiStream.PostQuantum.Crypto
{
    /// <summary>
    /// Optional ML-DSA-65 (NIST FIPS 204) signer for log batches / audit records.
    /// Feature-detects <see cref="MLDsa.IsSupported"/>; when unsupported, <see cref="IsSupported"/> is false
    /// and sign/verify throw <see cref="PlatformNotSupportedException"/> (callers should check first).
    /// </summary>
    public sealed class MlDsaPayloadSigner : ILogPayloadSigner, IDisposable
    {
        private readonly MLDsa? _key;
        private readonly byte[] _publicKey;
        private bool _disposed;

        public string AlgorithmId => CryptoAlgorithms.SignatureMlDsa65;

        public bool IsSupported { get; }

        public ReadOnlyMemory<byte> PublicKey => _publicKey;

        private MlDsaPayloadSigner(MLDsa? key, byte[] publicKey, bool isSupported)
        {
            _key = key;
            _publicKey = publicKey;
            IsSupported = isSupported;
        }

        public static bool IsPlatformSupported()
        {
            try { return MLDsa.IsSupported; }
            catch { return false; }
        }

        /// <summary>
        /// Generates a new ML-DSA-65 key. Returns a signer with <see cref="IsSupported"/> false when PQ is unavailable
        /// (does not throw — so logging setup never fails).
        /// </summary>
        public static MlDsaPayloadSigner CreateNew()
        {
            if (!IsPlatformSupported())
            {
                Console.Error.WriteLine("[CerbiStream.PostQuantum] ML-DSA-65 unavailable on this runtime/OS; signing disabled.");
                return new MlDsaPayloadSigner(null, Array.Empty<byte>(), false);
            }

            var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
            var publicKey = key.ExportMLDsaPublicKey();
            return new MlDsaPayloadSigner(key, publicKey, true);
        }

        public static MlDsaPayloadSigner Import(byte[] privateKey, byte[] publicKey)
        {
            if (!IsPlatformSupported())
            {
                Console.Error.WriteLine("[CerbiStream.PostQuantum] ML-DSA-65 unavailable; import stored as verify-only stub.");
                return new MlDsaPayloadSigner(null, publicKey ?? Array.Empty<byte>(), false);
            }

            var key = MLDsa.ImportMLDsaPrivateKey(MLDsaAlgorithm.MLDsa65, privateKey);
            var pub = publicKey ?? key.ExportMLDsaPublicKey();
            return new MlDsaPayloadSigner(key, pub, true);
        }

        public static MlDsaPayloadSigner ImportPublic(byte[] publicKey)
        {
            if (!IsPlatformSupported())
                return new MlDsaPayloadSigner(null, publicKey, false);

            var key = MLDsa.ImportMLDsaPublicKey(MLDsaAlgorithm.MLDsa65, publicKey);
            return new MlDsaPayloadSigner(key, publicKey, true);
        }

        public byte[] ExportPrivateKey()
        {
            EnsureSupported();
            return _key!.ExportMLDsaPrivateKey();
        }

        public byte[] Sign(ReadOnlySpan<byte> data)
        {
            EnsureSupported();
            return _key!.SignData(data.ToArray());
        }

        public bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
        {
            if (!IsSupported || _key is null)
                return false;
            return _key.VerifyData(data.ToArray(), signature.ToArray());
        }

        /// <summary>
        /// Signs a UTF-8 payload and returns a versioned JSON audit record.
        /// </summary>
        public string SignToAuditRecord(string payload)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
            var signature = Sign(bytes);
            var record = new SignedAuditRecord
            {
                Version = 1,
                Algorithm = AlgorithmId,
                Payload = payload,
                Signature = Convert.ToBase64String(signature),
                PublicKey = Convert.ToBase64String(_publicKey)
            };
            return JsonSerializer.Serialize(record);
        }

        public static bool VerifyAuditRecord(string auditRecordJson, out string? failureReason)
        {
            failureReason = null;
            SignedAuditRecord? record;
            try
            {
                record = JsonSerializer.Deserialize<SignedAuditRecord>(auditRecordJson);
            }
            catch (Exception ex)
            {
                failureReason = "Invalid audit JSON: " + ex.Message;
                return false;
            }

            if (record is null || string.IsNullOrEmpty(record.Payload) || string.IsNullOrEmpty(record.Signature) || string.IsNullOrEmpty(record.PublicKey))
            {
                failureReason = "Missing required audit fields.";
                return false;
            }

            if (!string.Equals(record.Algorithm, CryptoAlgorithms.SignatureMlDsa65, StringComparison.Ordinal))
            {
                failureReason = "Unsupported signature algorithm: " + record.Algorithm;
                return false;
            }

            if (!IsPlatformSupported())
            {
                failureReason = "ML-DSA not supported on this platform.";
                return false;
            }

            try
            {
                using var key = MLDsa.ImportMLDsaPublicKey(MLDsaAlgorithm.MLDsa65, Convert.FromBase64String(record.PublicKey));
                var ok = key.VerifyData(
                    System.Text.Encoding.UTF8.GetBytes(record.Payload),
                    Convert.FromBase64String(record.Signature));
                if (!ok) failureReason = "Signature mismatch (tamper detected).";
                return ok;
            }
            catch (Exception ex)
            {
                failureReason = "Verify failed: " + ex.Message;
                return false;
            }
        }

        private void EnsureSupported()
        {
            if (!IsSupported || _key is null)
                throw new PlatformNotSupportedException("ML-DSA-65 is not supported on this runtime/OS.");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _key?.Dispose();
            _disposed = true;
        }
    }

    public sealed class SignedAuditRecord
    {
        [JsonPropertyName("v")]
        public int Version { get; set; }

        [JsonPropertyName("alg")]
        public string Algorithm { get; set; } = CryptoAlgorithms.SignatureMlDsa65;

        [JsonPropertyName("payload")]
        public string Payload { get; set; } = string.Empty;

        [JsonPropertyName("sig")]
        public string Signature { get; set; } = string.Empty;

        [JsonPropertyName("pk")]
        public string PublicKey { get; set; } = string.Empty;
    }
}
