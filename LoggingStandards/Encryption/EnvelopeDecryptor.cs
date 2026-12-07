using System;
using System.Security.Cryptography;
using System.Text;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace CerbiStream.Encryption
{
    /// <summary>
    /// Decrypts both legacy raw Base64 AES-CBC payloads and CS2 envelopes.
    /// </summary>
    public sealed class EnvelopeDecryptor
    {
        private readonly byte[]? _legacyKey;
        private readonly byte[]? _legacyIv;
        private readonly byte[]? _aes256Key;
        private readonly IKeyEncapsulation? _keyEncapsulation;

        public EnvelopeDecryptor(
            byte[]? legacyAes128Key = null,
            byte[]? legacyAes128Iv = null,
            byte[]? aes256Key = null,
            IKeyEncapsulation? keyEncapsulation = null)
        {
            _legacyKey = legacyAes128Key;
            _legacyIv = legacyAes128Iv;
            _aes256Key = aes256Key;
            _keyEncapsulation = keyEncapsulation;
        }

        public string Decrypt(string payload)
        {
            if (CryptoEnvelope.IsEnvelope(payload))
            {
                if (!CryptoEnvelope.TryDecode(payload, out var envelope) || envelope is null)
                    throw new CryptographicException("Invalid CS2 envelope.");

                if (string.Equals(envelope.ContentEncryption, CryptoAlgorithms.Aes256Gcm, StringComparison.Ordinal))
                {
                    var usesWrap = !string.Equals(envelope.KeyWrap, CryptoAlgorithms.KeyWrapNone, StringComparison.Ordinal);
                    if (usesWrap)
                    {
                        if (_keyEncapsulation is null)
                            throw new CryptographicException("Envelope uses key wrap but no IKeyEncapsulation was configured.");
                        return new Aes256GcmEncryption(_keyEncapsulation).Decrypt(payload);
                    }

                    if (_aes256Key is null)
                        throw new CryptographicException("AES-256 key required for kw=none envelope.");
                    return new Aes256GcmEncryption(_aes256Key).Decrypt(payload);
                }

                if (string.Equals(envelope.ContentEncryption, CryptoAlgorithms.Aes128CbcPkcs7, StringComparison.Ordinal))
                    return DecryptLegacyCbc(Convert.FromBase64String(envelope.Ciphertext), envelope.Nonce);

                throw new CryptographicException($"Unsupported content encryption: {envelope.ContentEncryption}");
            }

            if (_legacyKey == null || _legacyIv == null)
                throw new CryptographicException("Legacy AES-CBC payload requires legacy key and IV.");

            return DecryptLegacyCbc(Convert.FromBase64String(payload), Convert.ToBase64String(_legacyIv));
        }

        private string DecryptLegacyCbc(byte[] buffer, string? ivBase64)
        {
            if (_legacyKey == null)
                throw new CryptographicException("Legacy AES key required.");

            var iv = ivBase64 != null ? Convert.FromBase64String(ivBase64) : _legacyIv
                ?? throw new CryptographicException("Legacy AES IV required.");

            using var aes = Aes.Create();
            aes.Key = _legacyKey;
            aes.IV = iv;
            using var ms = new System.IO.MemoryStream(buffer);
            using var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using var reader = new System.IO.StreamReader(cs, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        public static EnvelopeDecryptor FromOptions(Logging.Configuration.CerbiStreamOptions options)
            => new(
                options.EncryptionMode == EncryptionType.AES ? options.EncryptionKey : options.EncryptionKey?.Length == 16 ? options.EncryptionKey : null,
                options.EncryptionIV,
                options.EncryptionKey?.Length == 32 ? options.EncryptionKey : null,
                options.KeyEncapsulation);
    }
}
