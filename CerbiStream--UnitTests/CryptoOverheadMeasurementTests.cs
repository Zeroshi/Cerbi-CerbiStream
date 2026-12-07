using CerbiStream.Encryption;
using CerbiStream.Helpers;
using CerbiStream.PostQuantum.Crypto;
using System.Diagnostics;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace UnitTests
{
    /// <summary>
    /// Measured (not estimated) per-log encrypt overhead via Stopwatch.
    /// Writes numbers to test output for docs / PR reporting.
    /// </summary>
    public class CryptoOverheadMeasurementTests
    {
        private readonly ITestOutputHelper _output;

        public CryptoOverheadMeasurementTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Measure_PerLogOverhead_EachMode()
        {
            const int warmup = 50;
            const int iterations = 500;
            var payload = Encoding.UTF8.GetBytes("{\"level\":\"Information\",\"message\":\"user signed in\",\"userId\":\"abc-123\",\"ts\":\"2026-12-07T00:00:00Z\"}");
            var payloadStr = Encoding.UTF8.GetString(payload);

            var legacyKey = EncryptionHelpers.GenerateRandomKey();
            var legacyIv = EncryptionHelpers.GenerateRandomIV();
            var legacy = new AesEncryption(legacyKey, legacyIv);

            var gcmKey = EncryptionHelpers.GenerateRandomKey256();
            var gcm = new Aes256GcmEncryption(gcmKey);

            var material = HybridKeyEncapsulation.Generate(ClassicKemCurve.EcdhP256);
            var hybridKem = HybridKeyEncapsulation.FromMaterial(material);
            var hybrid = new Aes256GcmEncryption(hybridKem);

            var baselineNs = MeasureNanosecondsPerOp(warmup, iterations, () =>
            {
                _ = payloadStr.Length;
            });

            var legacyNs = MeasureNanosecondsPerOp(warmup, iterations, () =>
            {
                _ = legacy.Encrypt(payloadStr);
            });

            var gcmNs = MeasureNanosecondsPerOp(warmup, iterations, () =>
            {
                _ = gcm.Encrypt(payloadStr);
            });

            var hybridNs = MeasureNanosecondsPerOp(warmup, iterations, () =>
            {
                _ = hybrid.Encrypt(payloadStr);
            });

            double? mldsaNs = null;
            using var mldsa = MlDsaPayloadSigner.CreateNew();
            if (mldsa.IsSupported)
            {
                mldsaNs = MeasureNanosecondsPerOp(warmup, iterations, () =>
                {
                    _ = mldsa.Sign(payload);
                });
            }

            var report = new StringBuilder();
            report.AppendLine("CerbiStream crypto overhead (Stopwatch, measured)");
            report.AppendLine($"payload_bytes={payload.Length} warmup={warmup} iterations={iterations}");
            report.AppendLine($"noop_baseline_ns_per_op={baselineNs:F1}");
            report.AppendLine($"aes128_cbc_static_iv_ns_per_op={legacyNs:F1}");
            report.AppendLine($"aes256_gcm_static_key_ns_per_op={gcmNs:F1}");
            report.AppendLine($"aes256_gcm_hybrid_wrap_ns_per_op={hybridNs:F1} (pq_available={hybridKem.IsPostQuantumAvailable})");
            report.AppendLine(mldsaNs is null
                ? "mldsa65_sign_ns_per_op=n/a (MLDsa.IsSupported=false)"
                : $"mldsa65_sign_ns_per_op={mldsaNs:F1}");

            var text = report.ToString();
            _output.WriteLine(text);
            Directory.CreateDirectory("TestResults");
            var path = Path.Combine("TestResults", "crypto-overhead.txt");
            File.WriteAllText(path, text);
            // Also write under repo artifacts-friendly absolute path when present
            try
            {
                var art = "/opt/cursor/artifacts";
                if (Directory.Exists("/opt/cursor"))
                {
                    Directory.CreateDirectory(art);
                    File.WriteAllText(Path.Combine(art, "crypto-overhead.txt"), text);
                }
            }
            catch { /* ignore */ }

            Assert.True(legacyNs > 0);
            Assert.True(gcmNs > 0);
            Assert.True(hybridNs > 0);
        }

        private static double MeasureNanosecondsPerOp(int warmup, int iterations, Action action)
        {
            for (var i = 0; i < warmup; i++)
                action();

            var sw = Stopwatch.StartNew();
            for (var i = 0; i < iterations; i++)
                action();
            sw.Stop();
            return sw.Elapsed.TotalNanoseconds / iterations;
        }
    }
}
