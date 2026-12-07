using CerbiStream.Encryption;
using System.Security.Cryptography;

namespace CerbiStream.PostQuantum.Crypto
{
    /// <summary>
    /// Hybrid key encapsulation: classical ECDH (P-256 or X25519) plus ML-KEM-768 when supported.
    /// Feature-detects at runtime; falls back to classical-only with a clear diagnostic and never
    /// refuses to wrap solely because PQ APIs are unavailable.
    /// </summary>
    public sealed class HybridKeyEncapsulation : IKeyEncapsulation
    {
        private readonly ClassicKemCurve _preferredClassic;
        private readonly byte[] _classicPrivatePkcs8;
        private readonly byte[] _classicPublicSpki;
        private readonly byte[]? _mlKemDecapsulationKey;
        private readonly byte[]? _mlKemEncapsulationKey;
        private readonly bool _preferPostQuantum;
        private string? _fallbackDiagnostic;

        public string AlgorithmId { get; private set; }

        public bool IsPostQuantumAvailable { get; }

        public string? FallbackDiagnostic => _fallbackDiagnostic;

        public HybridKeyEncapsulation(
            ClassicKemCurve classicCurve,
            byte[] classicPrivateKeyPkcs8,
            byte[] classicPublicKeySpki,
            byte[]? mlKemDecapsulationKey = null,
            byte[]? mlKemEncapsulationKey = null,
            bool preferPostQuantum = true)
        {
            _preferredClassic = classicCurve;
            _classicPrivatePkcs8 = classicPrivateKeyPkcs8 ?? throw new ArgumentNullException(nameof(classicPrivateKeyPkcs8));
            _classicPublicSpki = classicPublicKeySpki ?? throw new ArgumentNullException(nameof(classicPublicKeySpki));
            _mlKemDecapsulationKey = mlKemDecapsulationKey;
            _mlKemEncapsulationKey = mlKemEncapsulationKey;
            _preferPostQuantum = preferPostQuantum;

            IsPostQuantumAvailable = DetectMlKem()
                && _mlKemEncapsulationKey is { Length: > 0 }
                && _mlKemDecapsulationKey is { Length: > 0 };

            AlgorithmId = ResolveAlgorithmId(IsPostQuantumAvailable && _preferPostQuantum, classicCurve);

            if (_preferPostQuantum && !IsPostQuantumAvailable)
            {
                _fallbackDiagnostic = "ML-KEM-768 unavailable on this runtime/OS; using classical "
                    + classicCurve + " only. Install OpenSSL 3.5+ (Linux) or a PQC-capable CNG stack (Windows).";
                Console.Error.WriteLine("[CerbiStream.PostQuantum] " + _fallbackDiagnostic);
            }
        }

        /// <summary>
        /// Generates a new hybrid key set (classic + ML-KEM when supported).
        /// </summary>
        public static HybridKeyMaterial Generate(ClassicKemCurve classicCurve = ClassicKemCurve.EcdhP256, bool preferPostQuantum = true)
        {
            if (!ClassicKem.IsCurveSupported(classicCurve))
            {
                if (classicCurve == ClassicKemCurve.X25519 && ClassicKem.IsCurveSupported(ClassicKemCurve.EcdhP256))
                {
                    Console.Error.WriteLine("[CerbiStream.PostQuantum] X25519 unsupported; generating ECDH-P256 keys instead.");
                    classicCurve = ClassicKemCurve.EcdhP256;
                }
                else
                {
                    throw new PlatformNotSupportedException($"Classic curve {classicCurve} is not supported on this platform.");
                }
            }

            using var classic = ClassicKem.Create(classicCurve);
            var classicPrivate = ClassicKem.ExportPrivatePkcs8(classic);
            var classicPublic = ClassicKem.ExportPublicSpki(classic);

            byte[]? mlKemDecap = null;
            byte[]? mlKemEncap = null;
            var mlKemSupported = DetectMlKem();
            if (mlKemSupported)
            {
                using var mlkem = MLKem.GenerateKey(MLKemAlgorithm.MLKem768);
                mlKemDecap = mlkem.ExportDecapsulationKey();
                mlKemEncap = mlkem.ExportEncapsulationKey();
            }

            return new HybridKeyMaterial
            {
                ClassicCurve = classicCurve,
                ClassicPrivateKeyPkcs8 = classicPrivate,
                ClassicPublicKeySpki = classicPublic,
                MlKemDecapsulationKey = mlKemDecap,
                MlKemEncapsulationKey = mlKemEncap,
                PreferPostQuantum = preferPostQuantum,
                IsPostQuantumAvailable = mlKemSupported
            };
        }

        public static HybridKeyEncapsulation FromMaterial(HybridKeyMaterial material)
            => new(
                material.ClassicCurve,
                material.ClassicPrivateKeyPkcs8,
                material.ClassicPublicKeySpki,
                material.MlKemDecapsulationKey,
                material.MlKemEncapsulationKey,
                material.PreferPostQuantum);

        public KeyWrapResult Wrap(ReadOnlySpan<byte> dataEncryptionKey)
        {
            try
            {
                var usePq = _preferPostQuantum && IsPostQuantumAvailable && _mlKemEncapsulationKey != null;
                var curve = _preferredClassic;
                if (!ClassicKem.IsCurveSupported(curve) && curve == ClassicKemCurve.X25519)
                    curve = ClassicKemCurve.EcdhP256;

                var (ephemeralPub, classicSecret) = ClassicKem.DeriveEphemeral(curve, _classicPublicSpki);

                byte[] kek;
                byte[]? kemCiphertext = null;
                string algId;
                string? diag = _fallbackDiagnostic;

                if (usePq)
                {
                    using var pub = MLKem.ImportEncapsulationKey(MLKemAlgorithm.MLKem768, _mlKemEncapsulationKey!);
                    pub.Encapsulate(out kemCiphertext, out var pqSecret);
                    kek = HybridHkdf.DeriveKek(classicSecret, pqSecret);
                    CryptographicOperations.ZeroMemory(pqSecret);
                    algId = ResolveAlgorithmId(true, curve);
                }
                else
                {
                    kek = HybridHkdf.DeriveKekClassicOnly(classicSecret);
                    algId = ResolveAlgorithmId(false, curve);
                    diag ??= "Wrapped with classical ECDH only (ML-KEM not used).";
                }

                CryptographicOperations.ZeroMemory(classicSecret);

                var wrapNonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
                var wrapped = new byte[dataEncryptionKey.Length];
                var wrapTag = new byte[AesGcm.TagByteSizes.MaxSize];
                using (var aes = new AesGcm(kek, wrapTag.Length))
                {
                    aes.Encrypt(wrapNonce, dataEncryptionKey, wrapped, wrapTag);
                }

                CryptographicOperations.ZeroMemory(kek);
                AlgorithmId = algId;

                return new KeyWrapResult
                {
                    AlgorithmId = algId,
                    WrappedKey = wrapped,
                    WrapNonce = wrapNonce,
                    WrapTag = wrapTag,
                    ClassicEphemeralPublicKey = ephemeralPub,
                    KemCiphertext = kemCiphertext,
                    Diagnostic = diag
                };
            }
            catch (Exception ex)
            {
                // Last-resort: do not leave callers without a wrap if PQ path threw unexpectedly.
                Console.Error.WriteLine($"[CerbiStream.PostQuantum] Hybrid wrap failed ({ex.GetType().Name}); attempting classical-only recovery.");
                return WrapClassicalOnly(dataEncryptionKey, "Hybrid wrap error: " + ex.Message);
            }
        }

        public byte[] Unwrap(CryptoEnvelope envelope)
        {
            if (envelope.WrappedKey is null || envelope.WrapNonce is null || envelope.WrapTag is null)
                throw new CryptographicException("Envelope missing wrapped key fields.");
            if (envelope.ClassicEphemeralPublicKey is null)
                throw new CryptographicException("Envelope missing classic ephemeral public key.");

            var wrapped = Convert.FromBase64String(envelope.WrappedKey);
            var wrapNonce = Convert.FromBase64String(envelope.WrapNonce);
            var wrapTag = Convert.FromBase64String(envelope.WrapTag);
            var ephemeral = Convert.FromBase64String(envelope.ClassicEphemeralPublicKey);

            var classicSecret = ClassicKem.DeriveWithPrivate(_classicPrivatePkcs8, ephemeral);
            byte[] kek;

            var isHybrid = envelope.KeyWrap.Contains("mlkem", StringComparison.OrdinalIgnoreCase)
                || envelope.KeyWrap.Contains("hybrid", StringComparison.OrdinalIgnoreCase);

            if (isHybrid)
            {
                if (!DetectMlKem())
                    throw new CryptographicException("Envelope requires ML-KEM but MLKem is not supported on this platform.");
                if (_mlKemDecapsulationKey is null || envelope.KemCiphertext is null)
                    throw new CryptographicException("ML-KEM material missing for unwrap.");

                using var priv = MLKem.ImportDecapsulationKey(MLKemAlgorithm.MLKem768, _mlKemDecapsulationKey);
                var pqSecret = priv.Decapsulate(Convert.FromBase64String(envelope.KemCiphertext));
                kek = HybridHkdf.DeriveKek(classicSecret, pqSecret);
                CryptographicOperations.ZeroMemory(pqSecret);
            }
            else
            {
                kek = HybridHkdf.DeriveKekClassicOnly(classicSecret);
            }

            CryptographicOperations.ZeroMemory(classicSecret);

            var dek = new byte[wrapped.Length];
            try
            {
                using var aes = new AesGcm(kek, wrapTag.Length);
                aes.Decrypt(wrapNonce, wrapped, wrapTag, dek);
                return dek;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(kek);
            }
        }

        private KeyWrapResult WrapClassicalOnly(ReadOnlySpan<byte> dataEncryptionKey, string diagnostic)
        {
            var curve = ClassicKem.IsCurveSupported(_preferredClassic) ? _preferredClassic : ClassicKemCurve.EcdhP256;
            var (ephemeralPub, classicSecret) = ClassicKem.DeriveEphemeral(curve, _classicPublicSpki);
            var kek = HybridHkdf.DeriveKekClassicOnly(classicSecret);
            CryptographicOperations.ZeroMemory(classicSecret);

            var wrapNonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
            var wrapped = new byte[dataEncryptionKey.Length];
            var wrapTag = new byte[AesGcm.TagByteSizes.MaxSize];
            using (var aes = new AesGcm(kek, wrapTag.Length))
            {
                aes.Encrypt(wrapNonce, dataEncryptionKey, wrapped, wrapTag);
            }

            CryptographicOperations.ZeroMemory(kek);
            _fallbackDiagnostic = diagnostic;
            var algId = ResolveAlgorithmId(false, curve);
            AlgorithmId = algId;

            return new KeyWrapResult
            {
                AlgorithmId = algId,
                WrappedKey = wrapped,
                WrapNonce = wrapNonce,
                WrapTag = wrapTag,
                ClassicEphemeralPublicKey = ephemeralPub,
                Diagnostic = diagnostic
            };
        }

        private static bool DetectMlKem()
        {
            try
            {
                return MLKem.IsSupported;
            }
            catch
            {
                return false;
            }
        }

        private static string ResolveAlgorithmId(bool hybrid, ClassicKemCurve curve)
        {
            if (hybrid)
            {
                return curve == ClassicKemCurve.X25519
                    ? CryptoAlgorithms.KeyWrapHybridX25519MlKem768
                    : CryptoAlgorithms.KeyWrapHybridEcdhP256MlKem768;
            }

            return curve == ClassicKemCurve.X25519
                ? CryptoAlgorithms.KeyWrapX25519
                : CryptoAlgorithms.KeyWrapEcdhP256;
        }
    }

    public sealed class HybridKeyMaterial
    {
        public ClassicKemCurve ClassicCurve { get; init; }
        public required byte[] ClassicPrivateKeyPkcs8 { get; init; }
        public required byte[] ClassicPublicKeySpki { get; init; }
        public byte[]? MlKemDecapsulationKey { get; init; }
        public byte[]? MlKemEncapsulationKey { get; init; }
        public bool PreferPostQuantum { get; init; } = true;
        public bool IsPostQuantumAvailable { get; init; }
    }
}
