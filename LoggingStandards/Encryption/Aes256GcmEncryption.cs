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

            const int tagSize = 16;
            var plaintext = Encoding.UTF8.GetBytes(data);
            var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[tagSize];

            var envelope = new CryptoEnvelope
            {
                Version = CryptoEnvelope.CurrentVersion,
                ContentEncryption = CryptoAlgorithms.Aes256Gcm,
                KeyWrap = wrap?.AlgorithmId ?? CryptoAlgorithms.KeyWrapNone,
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

            var aad = envelope.BuildAssociatedData();
            using (var aes = new AesGcm(dek, tagSize))
            {
                aes.Encrypt(nonce, plaintext, ciphertext, tag, aad);
            }

            if (_useEphemeralDek)
                CryptographicOperations.ZeroMemory(dek);

            envelope.Nonce = Convert.ToBase64String(nonce);
            envelope.Ciphertext = Convert.ToBase64String(ciphertext);
            envelope.Tag = Convert.ToBase64String(tag);
            return envelope.Encode();
        }

        public string Decrypt(string encrypted)
        {
            if (!IsEnabled) return encrypted;
            if (encrypted is null) throw new ArgumentNullException(nameof(encrypted));
            if (encrypted.Length > CryptoEnvelope.MaxEncodedLength)
                throw new CryptographicException("Envelope exceeds maximum allowed size.");

            if (!CryptoEnvelope.TryDecode(encrypted, out var envelope) || envelope is null)
                throw new CryptographicException("Payload is not a supported CerbiStream CS2 crypto envelope.");

            if (!string.Equals(envelope.ContentEncryption, CryptoAlgorithms.Aes256Gcm, StringComparison.Ordinal))
                throw new CryptographicException($"Unsupported content encryption algorithm: {envelope.ContentEncryption}");

            if (!CryptoEnvelope.IsSupportedKeyWrap(envelope.KeyWrap))
                throw new CryptographicException($"Unsupported key-wrap algorithm: {envelope.KeyWrap}");

            byte[] dek;
            if (!string.Equals(envelope.KeyWrap, CryptoAlgorithms.KeyWrapNone, StringComparison.Ordinal))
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
            if (tag.Length != 16)
                throw new CryptographicException("AES-GCM tag must be 16 bytes.");
            var plaintext = new byte[ciphertext.Length];
            var aad = envelope.BuildAssociatedData();

            try
            {
                using var aes = new AesGcm(dek, 16);
                aes.Decrypt(nonce, ciphertext, tag, plaintext, aad);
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
