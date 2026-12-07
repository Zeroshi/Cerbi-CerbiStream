using CerbiClientLogging.Interfaces.SendMessage;
using CerbiStream.Encryption;
using CerbiStream.Helpers;
using CerbiStream.Interfaces;
using CerbiStream.Logging.Configuration;
using CerbiStream.PostQuantum.Configuration;
using CerbiStream.PostQuantum.Crypto;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Cryptography;
using Xunit;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace UnitTests
{
    public class HybridKeyEncapsulationTests
    {
        [Fact]
        public void Generate_FallsBackWhenMlKemUnsupported_WithDiagnostic()
        {
            var material = HybridKeyEncapsulation.Generate(ClassicKemCurve.EcdhP256);
            var kem = HybridKeyEncapsulation.FromMaterial(material);

            Assert.Equal(MLKem.IsSupported, kem.IsPostQuantumAvailable);
            if (!MLKem.IsSupported)
            {
                Assert.False(string.IsNullOrEmpty(kem.FallbackDiagnostic));
                Assert.Contains("ML-KEM", kem.FallbackDiagnostic!, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void RoundTrip_ClassicFallback_WrapsAndDecryptsPayload()
        {
            var material = HybridKeyEncapsulation.Generate(ClassicKemCurve.EcdhP256, preferPostQuantum: true);
            var kem = HybridKeyEncapsulation.FromMaterial(material);
            var enc = new Aes256GcmEncryption(kem);

            var payload = "{\"event\":\"order\",\"id\":42}";
            var cipher = enc.Encrypt(payload);
            Assert.StartsWith(CryptoEnvelope.Prefix, cipher);
            Assert.True(CryptoEnvelope.TryDecode(cipher, out var envelope));
            Assert.Equal(CryptoAlgorithms.Aes256Gcm, envelope!.ContentEncryption);
            Assert.False(string.IsNullOrEmpty(envelope.WrappedKey));
            Assert.False(string.IsNullOrEmpty(envelope.ClassicEphemeralPublicKey));

            if (!MLKem.IsSupported)
            {
                Assert.Equal(CryptoAlgorithms.KeyWrapEcdhP256, envelope.KeyWrap);
                Assert.True(string.IsNullOrEmpty(envelope.KemCiphertext));
                Assert.False(string.IsNullOrEmpty(envelope.Diagnostic));
            }
            else
            {
                Assert.Equal(CryptoAlgorithms.KeyWrapHybridEcdhP256MlKem768, envelope.KeyWrap);
                Assert.False(string.IsNullOrEmpty(envelope.KemCiphertext));
            }

            Assert.Equal(payload, enc.Decrypt(cipher));
        }

        [Fact]
        public void RoundTrip_PreferClassicalOnly()
        {
            var material = HybridKeyEncapsulation.Generate(ClassicKemCurve.EcdhP256, preferPostQuantum: false);
            var kem = HybridKeyEncapsulation.FromMaterial(material);
            var enc = new Aes256GcmEncryption(kem);
            var cipher = enc.Encrypt("classic-only");
            CryptoEnvelope.TryDecode(cipher, out var envelope);
            Assert.Equal(CryptoAlgorithms.KeyWrapEcdhP256, envelope!.KeyWrap);
            Assert.Equal("classic-only", enc.Decrypt(cipher));
        }

        [Fact]
        public void OptionsExtension_WiresFactory()
        {
            var options = new CerbiStreamOptions()
                .WithHybridPostQuantumEncryption(out var material);
            Assert.NotNull(material.ClassicPrivateKeyPkcs8);
            Assert.Equal(EncryptionType.AES256GCM, options.EncryptionMode);
            Assert.NotNull(options.KeyEncapsulation);

            var encryption = EncryptionFactory.GetEncryption(options);
            Assert.IsType<Aes256GcmEncryption>(encryption);
            Assert.Equal("wired", encryption.Decrypt(encryption.Encrypt("wired")));
        }

        [Fact]
        public void FakeHybridProvider_RoundTrip_SimulatesMlKemFields()
        {
            // Exercises hybrid envelope fields even when OS ML-KEM is unavailable.
            var kem = new FakeHybridKem();
            var enc = new Aes256GcmEncryption(kem);
            var cipher = enc.Encrypt("simulated-pq");
            CryptoEnvelope.TryDecode(cipher, out var envelope);
            Assert.Equal(CryptoAlgorithms.KeyWrapHybridEcdhP256MlKem768, envelope!.KeyWrap);
            Assert.False(string.IsNullOrEmpty(envelope.KemCiphertext));
            Assert.Equal("simulated-pq", enc.Decrypt(cipher));
        }

        [Fact]
        public async Task Logging_EmitsEncryptedLog_WhenKemReportsFallback()
        {
            var material = HybridKeyEncapsulation.Generate(ClassicKemCurve.EcdhP256);
            var options = new CerbiStreamOptions()
                .WithHybridPostQuantumEncryption(HybridKeyEncapsulation.FromMaterial(material));

            var encryption = EncryptionFactory.GetEncryption(options);
            var mockQueue = new Mock<ISendMessage>();
            string? captured = null;
            mockQueue
                .Setup(q => q.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync((string payload, string _) =>
                {
                    captured = payload;
                    return true;
                });

            var mockJson = new Mock<IConvertToJson>();
            mockJson.Setup(j => j.ConvertMessageToJson(It.IsAny<object>()))
                .Returns("{\"message\":\"hi\"}");

            var logger = new CerbiClientLogging.Implementations.Logging(
                mockQueue.Object,
                mockJson.Object,
                encryption,
                options);

            var ok = await logger.LogEventAsync("EncryptFallback", LogLevel.Information);
            Assert.True(ok);
            Assert.False(string.IsNullOrEmpty(captured));
            Assert.StartsWith(CryptoEnvelope.Prefix, captured!);
            Assert.Equal("{\"message\":\"hi\"}", encryption.Decrypt(captured!));
        }

        private sealed class FakeHybridKem : IKeyEncapsulation
        {
            private byte[]? _dek;

            public string AlgorithmId => CryptoAlgorithms.KeyWrapHybridEcdhP256MlKem768;
            public bool IsPostQuantumAvailable => true;
            public string? FallbackDiagnostic => null;

            public KeyWrapResult Wrap(ReadOnlySpan<byte> dataEncryptionKey)
            {
                _dek = dataEncryptionKey.ToArray();
                return new KeyWrapResult
                {
                    AlgorithmId = AlgorithmId,
                    WrappedKey = (byte[])_dek.Clone(),
                    WrapNonce = new byte[12],
                    WrapTag = new byte[16],
                    ClassicEphemeralPublicKey = new byte[] { 1, 2, 3 },
                    KemCiphertext = new byte[] { 9, 9, 9 }
                };
            }

            public byte[] Unwrap(CryptoEnvelope envelope)
                => _dek ?? throw new CryptographicException("no dek");
        }
    }
}
