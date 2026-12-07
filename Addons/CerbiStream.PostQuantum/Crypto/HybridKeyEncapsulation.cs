using CerbiStream.Encryption;
using System.Security.Cryptography;

namespace CerbiStream.PostQuantum.Crypto
{
    /// <summary>
    /// Hybrid key encapsulation: classical ECDH (P-256 or X25519) plus ML-KEM-768 when supported.
    /// Feature-detects at construction. If ML-KEM is unavailable, uses classical-only with a diagnostic.
    /// Unexpected hybrid failures do not silently downgrade when PQ was requested and available.
    /// </summary>
    public sealed class HybridKeyEncapsulation : IKeyEncapsulation
    {
        private readonly ClassicKemCurve _classicCurve;
        private readonly byte[] _classicPrivatePkcs8;
        private readonly byte[] _classicPublicSpki;
        private readonly byte[]? _mlKemDecapsulationKey;
        private readonly byte[]? _mlKemEncapsulationKey;
        private readonly bool _preferPostQuantum;
        private readonly string? _constructionFallbackDiagnostic;

        public string AlgorithmId { get; private set; }

        public bool IsPostQuantumAvailable { get; }

        public string? FallbackDiagnostic => _constructionFallbackDiagnostic;

        public HybridKeyEncapsulation(
            ClassicKemCurve classicCurve,
            byte[] classicPrivateKeyPkcs8,
            byte[] classicPublicKeySpki,
            byte[]? mlKemDecapsulationKey = null,
            byte[]? mlKemEncapsulationKey = null,
            bool preferPostQuantum = true)
        {
            _classicCurve = classicCurve;
            _classicPrivatePkcs8 = classicPrivateKeyPkcs8 ?? throw new ArgumentNullException(nameof(classicPrivateKeyPkcs8));
            _classicPublicSpki = classicPublicKeySpki ?? throw new ArgumentNullException(nameof(classicPublicKeySpki));
            _mlKemDecapsulationKey = mlKemDecapsulationKey;
            _mlKemEncapsulationKey = mlKemEncapsulationKey;
            _preferPostQuantum = preferPostQuantum;

            if (!ClassicKem.IsCurveSupported(classicCurve))
                throw new PlatformNotSupportedException($"Classic curve {classicCurve} is not supported on this platform.");

            ValidateClassicKeyPair(_classicPrivatePkcs8, _classicPublicSpki);

            // Wrap needs only the recipient encapsulation (public) key.
            IsPostQuantumAvailable = DetectMlKem() && _mlKemEncapsulationKey is { Length: > 0 };

            if (DetectMlKem()
                && _mlKemEncapsulationKey is { Length: > 0 }
                && _mlKemDecapsulationKey is { Length: > 0 })
            {
                ValidateMlKemKeyPair(_mlKemDecapsulationKey, _mlKemEncapsulationKey);
            }

            AlgorithmId = ResolveAlgorithmId(IsPostQuantumAvailable && _preferPostQuantum, classicCurve);

            if (_preferPostQuantum && !IsPostQuantumAvailable)
            {
                _constructionFallbackDiagnostic = "ML-KEM-768 unavailable on this runtime/OS; using classical "
                    + classicCurve + " only. Install OpenSSL 3.5+ (Linux) or a PQC-capable CNG stack (Windows).";
                Console.Error.WriteLine("[CerbiStream.PostQuantum] " + _constructionFallbackDiagnostic);
            }
        }

        public static HybridKeyMaterial Generate(ClassicKemCurve classicCurve = ClassicKemCurve.EcdhP256, bool preferPostQuantum = true)
        {
            if (!ClassicKem.IsCurveSupported(classicCurve))
                throw new PlatformNotSupportedException($"Classic curve {classicCurve} is not supported on this platform.");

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
            var usePq = _preferPostQuantum && IsPostQuantumAvailable && _mlKemEncapsulationKey != null;

            // Curve support was validated at construction; avoid per-message ECDH probe cost.
            var (ephemeralPub, classicSecret) = ClassicKem.DeriveEphemeral(_classicCurve, _classicPublicSpki);

            byte[] kek;
            byte[]? kemCiphertext = null;
            string algId;
            string? diag = usePq ? null : _constructionFallbackDiagnostic;

            try
            {
                if (usePq)
                {
                    try
                    {
                        using var pub = MLKem.ImportEncapsulationKey(MLKemAlgorithm.MLKem768, _mlKemEncapsulationKey!);
                        pub.Encapsulate(out kemCiphertext, out var pqSecret);
                        kek = HybridHkdf.DeriveKek(classicSecret, pqSecret);
                        CryptographicOperations.ZeroMemory(pqSecret);
                        algId = ResolveAlgorithmId(true, _classicCurve);
                    }
                    catch (Exception ex)
                    {
                        // Do not silently downgrade when hybrid PQ was requested and available.
                        CryptographicOperations.ZeroMemory(classicSecret);
                        throw new CryptographicException(
                            "Hybrid ML-KEM wrap failed while post-quantum support was available. " +
                            "Refusing classical-only downgrade for this message.", ex);
                    }
                }
                else
                {
                    kek = HybridHkdf.DeriveKekClassicOnly(classicSecret);
                    algId = ResolveAlgorithmId(false, _classicCurve);
                    diag ??= "Wrapped with classical ECDH only (ML-KEM not used).";
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(classicSecret);
            }

            const int tagSize = 16;
            var wrapNonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
            var wrapped = new byte[dataEncryptionKey.Length];
            var wrapTag = new byte[tagSize];
            var wrapAad = EncodingAad(algId);
            using (var aes = new AesGcm(kek, tagSize))
            {
                aes.Encrypt(wrapNonce, dataEncryptionKey, wrapped, wrapTag, wrapAad);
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

        public byte[] Unwrap(CryptoEnvelope envelope)
        {
            if (envelope.WrappedKey is null || envelope.WrapNonce is null || envelope.WrapTag is null)
                throw new CryptographicException("Envelope missing wrapped key fields.");
            if (envelope.ClassicEphemeralPublicKey is null)
                throw new CryptographicException("Envelope missing classic ephemeral public key.");
            if (!CryptoEnvelope.IsSupportedKeyWrap(envelope.KeyWrap)
                || string.Equals(envelope.KeyWrap, CryptoAlgorithms.KeyWrapNone, StringComparison.Ordinal))
                throw new CryptographicException($"Unsupported or missing key-wrap algorithm: {envelope.KeyWrap}");

            var wrapped = Convert.FromBase64String(envelope.WrappedKey);
            var wrapNonce = Convert.FromBase64String(envelope.WrapNonce);
            var wrapTag = Convert.FromBase64String(envelope.WrapTag);
            if (wrapTag.Length != 16)
                throw new CryptographicException("Wrapped-key GCM tag must be 16 bytes.");
            var ephemeral = Convert.FromBase64String(envelope.ClassicEphemeralPublicKey);

            var classicSecret = ClassicKem.DeriveWithPrivate(_classicPrivatePkcs8, ephemeral);
            byte[] kek;

            var isHybrid = envelope.KeyWrap is CryptoAlgorithms.KeyWrapHybridEcdhP256MlKem768
                or CryptoAlgorithms.KeyWrapHybridX25519MlKem768;

            try
            {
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
            }
            finally
            {
                CryptographicOperations.ZeroMemory(classicSecret);
            }

            var dek = new byte[wrapped.Length];
            try
            {
                var wrapAad = EncodingAad(envelope.KeyWrap);
                using var aes = new AesGcm(kek, 16);
                aes.Decrypt(wrapNonce, wrapped, wrapTag, dek, wrapAad);
                return dek;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(kek);
            }
        }

        private static byte[] EncodingAad(string algorithmId)
            => System.Text.Encoding.UTF8.GetBytes("kw=" + algorithmId);

        private static void ValidateClassicKeyPair(byte[] privatePkcs8, byte[] publicSpki)
        {
            using var privateEcdh = ECDiffieHellman.Create();
            privateEcdh.ImportPkcs8PrivateKey(privatePkcs8, out _);
            var derived = privateEcdh.ExportSubjectPublicKeyInfo();
            if (!CryptographicOperations.FixedTimeEquals(derived, publicSpki))
                throw new CryptographicException("Classic ECDH public key does not match the provided private key.");
        }

        private static void ValidateMlKemKeyPair(byte[] decapsulationKey, byte[] encapsulationKey)
        {
            using var priv = MLKem.ImportDecapsulationKey(MLKemAlgorithm.MLKem768, decapsulationKey);
            var derived = priv.ExportEncapsulationKey();
            if (!CryptographicOperations.FixedTimeEquals(derived, encapsulationKey))
                throw new CryptographicException("ML-KEM encapsulation key does not match the provided decapsulation key.");
        }

        private static bool DetectMlKem()
        {
            try { return MLKem.IsSupported; }
            catch { return false; }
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
