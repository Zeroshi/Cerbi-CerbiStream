using CerbiStream.Encryption;
using CerbiStream.Helpers;
using CerbiStream.Logging.Configuration;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace UnitTests
{
    public class Aes256GcmEncryptionTests
    {
        [Fact]
        public void RoundTrip_StaticKey_ProducesCs2Envelope()
        {
            var key = EncryptionHelpers.GenerateRandomKey256();
            var enc = new Aes256GcmEncryption(key);
            var payload = "{\"msg\":\"hello\",\"n\":1}";

            var cipher = enc.Encrypt(payload);
            Assert.StartsWith(CryptoEnvelope.Prefix, cipher);
            Assert.True(CryptoEnvelope.TryDecode(cipher, out var envelope));
            Assert.Equal(CryptoAlgorithms.Aes256Gcm, envelope!.ContentEncryption);
            Assert.Equal(CryptoAlgorithms.KeyWrapNone, envelope.KeyWrap);
            Assert.False(string.IsNullOrEmpty(envelope.Nonce));
            Assert.False(string.IsNullOrEmpty(envelope.Tag));

            var plain = enc.Decrypt(cipher);
            Assert.Equal(payload, plain);
        }

        [Fact]
        public void DistinctNonces_PerEncrypt()
        {
            var key = EncryptionHelpers.GenerateRandomKey256();
            var enc = new Aes256GcmEncryption(key);
            CryptoEnvelope.TryDecode(enc.Encrypt("a"), out var e1);
            CryptoEnvelope.TryDecode(enc.Encrypt("a"), out var e2);
            Assert.NotEqual(e1!.Nonce, e2!.Nonce);
            Assert.NotEqual(e1.Ciphertext, e2.Ciphertext);
        }

        [Fact]
        public void TamperedCiphertext_Throws()
        {
            var key = EncryptionHelpers.GenerateRandomKey256();
            var enc = new Aes256GcmEncryption(key);
            var cipher = enc.Encrypt("sensitive");
            Assert.True(CryptoEnvelope.TryDecode(cipher, out var envelope));
            var ct = Convert.FromBase64String(envelope!.Ciphertext);
            ct[0] ^= 0x5A;
            envelope.Ciphertext = Convert.ToBase64String(ct);
            var tampered = envelope.Encode();
            Assert.ThrowsAny<CryptographicException>(() => enc.Decrypt(tampered));
        }

        [Fact]
        public void Factory_CreatesAes256Gcm()
        {
            var key = EncryptionHelpers.GenerateRandomKey256();
            var options = new CerbiStreamOptions()
                .WithAes256GcmEncryption()
                .WithEncryptionKey(key);
            var encryption = EncryptionFactory.GetEncryption(options);
            Assert.IsType<Aes256GcmEncryption>(encryption);
            Assert.Equal(EncryptionType.AES256GCM, encryption.EncryptionMethod);
            var round = encryption.Decrypt(encryption.Encrypt("factory"));
            Assert.Equal("factory", round);
        }

        [Fact]
        public void Factory_Requires32ByteKey()
        {
            var options = new CerbiStreamOptions()
                .WithAes256GcmEncryption()
                .WithEncryptionKey(new byte[16]);
            Assert.Throws<InvalidOperationException>(() => EncryptionFactory.GetEncryption(options));
        }

        [Fact]
        public void EnvelopeDecryptor_DecryptsLegacyAesCbc()
        {
            var key = Encoding.UTF8.GetBytes("1234567890123456");
            var iv = Encoding.UTF8.GetBytes("1234567890123456");
            var legacy = new AesEncryption(key, iv);
            var encrypted = legacy.Encrypt("legacy-payload");

            var decryptor = new EnvelopeDecryptor(legacyAes128Key: key, legacyAes128Iv: iv);
            Assert.Equal("legacy-payload", decryptor.Decrypt(encrypted));
        }

        [Fact]
        public void EnvelopeDecryptor_DecryptsCs2()
        {
            var key = EncryptionHelpers.GenerateRandomKey256();
            var enc = new Aes256GcmEncryption(key);
            var cipher = enc.Encrypt("v2");
            var decryptor = new EnvelopeDecryptor(aes256Key: key);
            Assert.Equal("v2", decryptor.Decrypt(cipher));
        }
    }
}
