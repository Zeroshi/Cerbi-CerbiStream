using CerbiStream.Encryption;
using CerbiStream.Logging.Configuration;
using CerbiStream.PostQuantum.Crypto;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace CerbiStream.PostQuantum.Configuration
{
    /// <summary>
    /// Fluent helpers for opt-in post-quantum ready encryption and signing.
    /// </summary>
    public static class PostQuantumOptionsExtensions
    {
        /// <summary>
        /// Enables AES-256-GCM with hybrid key encapsulation (classical + ML-KEM-768 when supported).
        /// </summary>
        public static CerbiStreamOptions WithHybridPostQuantumEncryption(
            this CerbiStreamOptions options,
            HybridKeyEncapsulation keyEncapsulation)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(keyEncapsulation);
            return options
                .WithEncryptionMode(EncryptionType.AES256GCM)
                .WithKeyEncapsulation(keyEncapsulation);
        }

        /// <summary>
        /// Generates hybrid keys and enables AES-256-GCM with hybrid wrap.
        /// Safe when ML-KEM is unsupported (classical fallback + diagnostic).
        /// </summary>
        public static CerbiStreamOptions WithHybridPostQuantumEncryption(
            this CerbiStreamOptions options,
            out HybridKeyMaterial keyMaterial,
            ClassicKemCurve classicCurve = ClassicKemCurve.EcdhP256)
        {
            keyMaterial = HybridKeyEncapsulation.Generate(classicCurve);
            var kem = HybridKeyEncapsulation.FromMaterial(keyMaterial);
            return options.WithHybridPostQuantumEncryption(kem);
        }

        public static CerbiStreamOptions WithMlDsaSigning(this CerbiStreamOptions options, MlDsaPayloadSigner signer)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(signer);
            return options.WithPayloadSigner(signer);
        }
    }
}
