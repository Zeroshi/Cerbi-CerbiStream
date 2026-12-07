using CerbiStream.Encryption;
using CerbiStream.PostQuantum.Crypto;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace UnitTests
{
    public class MlDsaPayloadSignerTests
    {
        [Fact]
        public void CreateNew_DoesNotThrow_WhenUnsupported()
        {
            using var signer = MlDsaPayloadSigner.CreateNew();
            Assert.Equal(MLDsa.IsSupported, signer.IsSupported);
            Assert.Equal(CryptoAlgorithms.SignatureMlDsa65, signer.AlgorithmId);
        }

        [Fact]
        public void SignVerify_RoundTrip_OrSkipWhenUnsupported()
        {
            using var signer = MlDsaPayloadSigner.CreateNew();
            if (!signer.IsSupported)
            {
                Assert.Throws<PlatformNotSupportedException>(() => signer.Sign("batch"u8));
                return;
            }

            var data = Encoding.UTF8.GetBytes("{\"batch\":[1,2,3]}");
            var sig = signer.Sign(data);
            Assert.True(signer.Verify(data, sig));

            data[0] ^= 0xFF;
            Assert.False(signer.Verify(data, sig));
        }

        [Fact]
        public void AuditRecord_DetectsTamper_WhenSupported()
        {
            using var signer = MlDsaPayloadSigner.CreateNew();
            if (!signer.IsSupported)
            {
                Assert.False(MlDsaPayloadSigner.VerifyAuditRecord("{}", out var reason));
                Assert.False(string.IsNullOrEmpty(reason));
                return;
            }

            var record = signer.SignToAuditRecord("audit-line");
            Assert.True(MlDsaPayloadSigner.VerifyAuditRecord(record, out _));

            var tampered = record.Replace("audit-line", "audit-LINE", StringComparison.Ordinal);
            Assert.False(MlDsaPayloadSigner.VerifyAuditRecord(tampered, out var fail));
            Assert.Contains("tamper", fail!, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void HmacTestDouble_VerifyHelper_DetectsTamper()
        {
            // Portable tamper-evidence test for CI hosts without ML-DSA OS support.
            var signer = new HmacSha256Signer(Encoding.UTF8.GetBytes("test-hmac-key-32-bytes-long!!!!"));
            var data = Encoding.UTF8.GetBytes("record");
            var sig = signer.Sign(data);
            Assert.True(signer.Verify(data, sig));
            data[0] ^= 1;
            Assert.False(signer.Verify(data, sig));
        }

        private sealed class HmacSha256Signer : ILogPayloadSigner
        {
            private readonly byte[] _key;
            public HmacSha256Signer(byte[] key) => _key = key;
            public string AlgorithmId => "HMAC-SHA256-TEST";
            public byte[] Sign(ReadOnlySpan<byte> data) => HMACSHA256.HashData(_key, data);
            public bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
                => CryptographicOperations.FixedTimeEquals(Sign(data), signature.ToArray());
        }
    }
}
