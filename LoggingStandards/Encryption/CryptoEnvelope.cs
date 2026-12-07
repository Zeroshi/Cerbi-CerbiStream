using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CerbiStream.Encryption
{
    /// <summary>
    /// Versioned, crypto-agile envelope for encrypted log payloads.
    /// Legacy AES-CBC outputs remain raw Base64 (no prefix) and are still decryptable.
    /// </summary>
    public sealed class CryptoEnvelope
    {
        public const string Prefix = "CS2.";
        public const int CurrentVersion = 2;
        public const int MaxEncodedLength = 1_048_576; // 1 MiB

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = null,
            WriteIndented = false
        };

        [JsonPropertyName("v")]
        public int Version { get; set; } = CurrentVersion;

        /// <summary>Content encryption algorithm id (e.g. AES-256-GCM).</summary>
        [JsonPropertyName("ce")]
        public string ContentEncryption { get; set; } = CryptoAlgorithms.Aes256Gcm;

        /// <summary>Key-wrap / KEM algorithm id.</summary>
        [JsonPropertyName("kw")]
        public string KeyWrap { get; set; } = CryptoAlgorithms.KeyWrapNone;

        /// <summary>Nonce / IV (Base64).</summary>
        [JsonPropertyName("n")]
        public string? Nonce { get; set; }

        /// <summary>Ciphertext (Base64). For GCM this is ciphertext only; tag is separate.</summary>
        [JsonPropertyName("c")]
        public string Ciphertext { get; set; } = string.Empty;

        /// <summary>AEAD authentication tag (Base64), when applicable.</summary>
        [JsonPropertyName("t")]
        public string? Tag { get; set; }

        /// <summary>Wrapped data-encryption key (Base64), when key wrap is used.</summary>
        [JsonPropertyName("wk")]
        public string? WrappedKey { get; set; }

        /// <summary>Nonce used when wrapping the DEK (Base64).</summary>
        [JsonPropertyName("wn")]
        public string? WrapNonce { get; set; }

        /// <summary>AEAD tag for wrapped DEK (Base64).</summary>
        [JsonPropertyName("wt")]
        public string? WrapTag { get; set; }

        /// <summary>Classic ephemeral public key (Base64), when ECDH/X25519 is used.</summary>
        [JsonPropertyName("ke")]
        public string? ClassicEphemeralPublicKey { get; set; }

        /// <summary>ML-KEM encapsulation ciphertext (Base64).</summary>
        [JsonPropertyName("kc")]
        public string? KemCiphertext { get; set; }

        /// <summary>Non-secret diagnostic (e.g. PQ unsupported fallback).</summary>
        [JsonPropertyName("diag")]
        public string? Diagnostic { get; set; }

        /// <summary>Extension bag for future algorithm parameters without format break.</summary>
        [JsonPropertyName("x")]
        public Dictionary<string, string>? Extensions { get; set; }

        public string Encode()
        {
            var json = JsonSerializer.Serialize(this, JsonOptions);
            return Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }

        /// <summary>
        /// Canonical AEAD associated data covering version and algorithm identifiers.
        /// </summary>
        public byte[] BuildAssociatedData()
            => Encoding.UTF8.GetBytes($"v={Version}|ce={ContentEncryption}|kw={KeyWrap}");

        public static bool TryDecode(string payload, out CryptoEnvelope? envelope)
        {
            envelope = null;
            if (string.IsNullOrEmpty(payload) || !payload.StartsWith(Prefix, StringComparison.Ordinal))
                return false;
            if (payload.Length > MaxEncodedLength)
                return false;

            try
            {
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload.Substring(Prefix.Length)));
                if (json.Length > MaxEncodedLength)
                    return false;

                envelope = JsonSerializer.Deserialize<CryptoEnvelope>(json, JsonOptions);
                if (envelope is null
                    || envelope.Version != CurrentVersion
                    || string.IsNullOrEmpty(envelope.ContentEncryption)
                    || string.IsNullOrEmpty(envelope.KeyWrap))
                {
                    envelope = null;
                    return false;
                }

                return true;
            }
            catch
            {
                envelope = null;
                return false;
            }
        }

        public static bool IsEnvelope(string payload)
            => !string.IsNullOrEmpty(payload) && payload.StartsWith(Prefix, StringComparison.Ordinal);

        public static bool IsSupportedKeyWrap(string keyWrap)
            => keyWrap is CryptoAlgorithms.KeyWrapNone
                or CryptoAlgorithms.KeyWrapEcdhP256
                or CryptoAlgorithms.KeyWrapX25519
                or CryptoAlgorithms.KeyWrapHybridEcdhP256MlKem768
                or CryptoAlgorithms.KeyWrapHybridX25519MlKem768;
    }
}
