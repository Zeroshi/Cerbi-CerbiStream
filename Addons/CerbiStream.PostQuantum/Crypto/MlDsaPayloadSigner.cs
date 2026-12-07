using CerbiStream.Encryption;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CerbiStream.PostQuantum.Crypto
{
    /// <summary>
    /// Optional ML-DSA-65 (NIST FIPS 204) signer for log batches / audit records.
    /// </summary>
    public sealed class MlDsaPayloadSigner : ILogPayloadSigner, IDisposable
    {
        public const int AuditRecordVersion = 1;
        public const int MaxAuditRecordLength = 1_048_576;

        private readonly MLDsa? _key;
        private readonly byte[] _publicKey;
        private bool _disposed;

        public string AlgorithmId => CryptoAlgorithms.SignatureMlDsa65;

        public bool IsSupported { get; }

        public bool IsAvailable => IsSupported;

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

        public static MlDsaPayloadSigner Import(byte[] privateKey)
        {
            if (!IsPlatformSupported())
            {
                Console.Error.WriteLine("[CerbiStream.PostQuantum] ML-DSA-65 unavailable; import stored as unsupported stub.");
                return new MlDsaPayloadSigner(null, Array.Empty<byte>(), false);
            }

            var key = MLDsa.ImportMLDsaPrivateKey(MLDsaAlgorithm.MLDsa65, privateKey);
            var pub = key.ExportMLDsaPublicKey();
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

        public string WrapSignedPayload(string payload) => SignToAuditRecord(payload);

        public string SignToAuditRecord(string payload)
        {
            payload ??= string.Empty;
            var signedBytes = BuildSignedBytes(AuditRecordVersion, AlgorithmId, payload);
            var signature = Sign(signedBytes);
            var record = new SignedAuditRecord
            {
                Version = AuditRecordVersion,
                Algorithm = AlgorithmId,
                Payload = payload,
                Signature = Convert.ToBase64String(signature),
                PublicKey = Convert.ToBase64String(_publicKey)
            };
            return JsonSerializer.Serialize(record);
        }

        /// <summary>
        /// Verifies an audit record against a trusted public key supplied independently of the record.
        /// </summary>
        public static bool VerifyAuditRecord(string auditRecordJson, ReadOnlySpan<byte> trustedPublicKey, out string? failureReason)
        {
            failureReason = null;
            if (string.IsNullOrEmpty(auditRecordJson))
            {
                failureReason = "Missing audit JSON.";
                return false;
            }

            if (auditRecordJson.Length > MaxAuditRecordLength)
            {
                failureReason = "Audit record exceeds maximum allowed size.";
                return false;
            }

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

            if (record is null || record.Payload is null || string.IsNullOrEmpty(record.Signature))
            {
                failureReason = "Missing required audit fields.";
                return false;
            }

            if (record.Version != AuditRecordVersion)
            {
                failureReason = "Unsupported audit record version: " + record.Version;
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

            if (!string.IsNullOrEmpty(record.PublicKey))
            {
                try
                {
                    var embedded = Convert.FromBase64String(record.PublicKey);
                    if (!CryptographicOperations.FixedTimeEquals(embedded, trustedPublicKey))
                    {
                        failureReason = "Embedded public key does not match trusted public key.";
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    failureReason = "Invalid embedded public key: " + ex.Message;
                    return false;
                }
            }

            try
            {
                using var key = MLDsa.ImportMLDsaPublicKey(MLDsaAlgorithm.MLDsa65, trustedPublicKey.ToArray());
                var signedBytes = BuildSignedBytes(record.Version, record.Algorithm, record.Payload);
                var ok = key.VerifyData(signedBytes, Convert.FromBase64String(record.Signature));
                if (!ok) failureReason = "Signature mismatch (tamper detected).";
                return ok;
            }
            catch (Exception ex)
            {
                failureReason = "Verify failed: " + ex.Message;
                return false;
            }
        }

        internal static byte[] BuildSignedBytes(int version, string algorithm, string payload)
            => Encoding.UTF8.GetBytes($"v={version}|alg={algorithm}|payload={payload}");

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
