using CerbiClientLogging.Interfaces;
using System;
using System.Security.Cryptography;
using System.Text;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace CerbiStream.Encryption
{
    /// <summary>
    /// Recommended payload encryption: AES-256-GCM with a versioned envelope.
    /// Optionally wraps the per-message DEK via <see cref="IKeyEncapsulation"/>.
    /// </summary>
    public sealed class Aes256GcmEncryption : IEncryption
    {
        private readonly byte[]? _staticKey;
        private readonly IKeyEncapsulation? _keyEncapsulation;
        private readonly bool _useEphemeralDek;

        public bool IsEnabled { get; }

        public EncryptionType EncryptionMethod => EncryptionType.AES256GCM;

        /// <summary>
        /// Encrypt with a static 32-byte AES-256 key (no asymmetric wrap).
        /// </summary>
        public Aes256GcmEncryption(byte[] key, bool enable = true)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (key.Length != 32)
                throw new ArgumentException("AES-256-GCM requires a 32-byte key.", nameof(key));

            _staticKey = (byte[])key.Clone();
            _keyEncapsulation = null;
            _useEphemeralDek = false;
            IsEnabled = enable;
        }

        /// <summary>
        /// Encrypt with a fresh DEK per message, wrapped by the given KEM provider.
        /// </summary>
        public Aes256GcmEncryption(IKeyEncapsulation keyEncapsulation, bool enable = true)
        {
            _keyEncapsulation = keyEncapsulation ?? throw new ArgumentNullException(nameof(keyEncapsulation));
            _staticKey = null;
            _useEphemeralDek = true;
            IsEnabled = enable;
        }

        public string Encrypt(string data)
        {
            if (!IsEnabled) return data;
            if (data is null) throw new ArgumentNullException(nameof(data));

            try
            {
                byte[] dek;
                KeyWrapResult? wrap = null;

                if (_useEphemeralDek)
                {
                    dek = RandomNumberGenerator.GetBytes(32);
                    wrap = _keyEncapsulation!.Wrap(dek);
                }
                else
                {
                    dek = _staticKey!;
                }

                var plaintext = Encoding.UTF8.GetBytes(data);
                var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
                var ciphertext = new byte[plaintext.Length];
                var tag = new byte[AesGcm.TagByteSizes.MaxSize];

                using (var aes = new AesGcm(dek, tag.Length))
                {
                    aes.Encrypt(nonce, plaintext, ciphertext, tag);
                }

                if (_useEphemeralDek)
                    CryptographicOperations.ZeroMemory(dek);

                var envelope = new CryptoEnvelope
                {
                    Version = CryptoEnvelope.CurrentVersion,
                    ContentEncryption = CryptoAlgorithms.Aes256Gcm,
                    KeyWrap = wrap?.AlgorithmId ?? CryptoAlgorithms.KeyWrapNone,
                    Nonce = Convert.ToBase64String(nonce),
                    Ciphertext = Convert.ToBase64String(ciphertext),
                    Tag = Convert.ToBase64String(tag),
                    Diagnostic = wrap?.Diagnostic
                };

                if (wrap != null)
                {
                    envelope.WrappedKey = Convert.ToBase64String(wrap.WrappedKey);
                    envelope.WrapNonce = Convert.ToBase64String(wrap.WrapNonce);
                    envelope.WrapTag = Convert.ToBase64String(wrap.WrapTag);
                    if (wrap.ClassicEphemeralPublicKey != null)
                        envelope.ClassicEphemeralPublicKey = Convert.ToBase64String(wrap.ClassicEphemeralPublicKey);
                    if (wrap.KemCiphertext != null)
                        envelope.KemCiphertext = Convert.ToBase64String(wrap.KemCiphertext);
                }

                return envelope.Encode();
            }
            catch (Exception ex) when (_useEphemeralDek)
            {
                // Never fail logging because PQ/wrap failed: fall back to leaving plaintext with diagnostic prefix is wrong.
                // Instead, rethrow only if static path; for wrap path emit clear diagnostic via Console and rethrow
                // only when no recovery is possible. Callers that want soft-fail should use HybridKeyEncapsulation's own fallback.
                Console.Error.WriteLine($"[CerbiStream] AES-256-GCM encrypt failed: {ex.GetType().Name}: {ex.Message}");
                throw;
            }
        }

        public string Decrypt(string encrypted)
        {
            if (!IsEnabled) return encrypted;
            if (encrypted is null) throw new ArgumentNullException(nameof(encrypted));

            // Legacy raw Base64 AES-CBC is not handled here; use AesEncryption / EncryptionFactory decrypt routing.
            if (!CryptoEnvelope.TryDecode(encrypted, out var envelope) || envelope is null)
                throw new CryptographicException("Payload is not a CerbiStream CS2 crypto envelope.");

            if (!string.Equals(envelope.ContentEncryption, CryptoAlgorithms.Aes256Gcm, StringComparison.Ordinal))
                throw new CryptographicException($"Unsupported content encryption algorithm: {envelope.ContentEncryption}");

            byte[] dek;
            if (!string.Equals(envelope.KeyWrap, CryptoAlgorithms.KeyWrapNone, StringComparison.Ordinal)
                && !string.IsNullOrEmpty(envelope.KeyWrap))
            {
                if (_keyEncapsulation is null)
                    throw new CryptographicException("Envelope uses key wrap but no IKeyEncapsulation was configured for decrypt.");
                dek = _keyEncapsulation.Unwrap(envelope);
            }
            else
            {
                if (_staticKey is null)
                    throw new CryptographicException("Envelope has no wrapped key and no static AES key was configured.");
                dek = _staticKey;
            }

            var nonce = Convert.FromBase64String(envelope.Nonce ?? throw new CryptographicException("Missing nonce."));
            var ciphertext = Convert.FromBase64String(envelope.Ciphertext);
            var tag = Convert.FromBase64String(envelope.Tag ?? throw new CryptographicException("Missing tag."));
            var plaintext = new byte[ciphertext.Length];

            try
            {
                using var aes = new AesGcm(dek, tag.Length);
                aes.Decrypt(nonce, ciphertext, tag, plaintext);
            }
            finally
            {
                if (_useEphemeralDek)
                    CryptographicOperations.ZeroMemory(dek);
            }

            return Encoding.UTF8.GetString(plaintext);
        }
    }
}
