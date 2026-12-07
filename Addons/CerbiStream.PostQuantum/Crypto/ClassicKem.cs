using System.Security.Cryptography;

namespace CerbiStream.PostQuantum.Crypto
{
    public enum ClassicKemCurve
    {
        EcdhP256,
        X25519
    }

    /// <summary>
    /// Classical ECDH contribution for hybrid KEM (quantum-vulnerable alone; used with ML-KEM).
    /// </summary>
    internal static class ClassicKem
    {
        public static bool IsCurveSupported(ClassicKemCurve curve)
        {
            try
            {
                using var _ = Create(curve);
                return true;
            }
            catch (PlatformNotSupportedException)
            {
                return false;
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        public static ECDiffieHellman Create(ClassicKemCurve curve)
        {
            return curve switch
            {
                ClassicKemCurve.EcdhP256 => ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256),
                ClassicKemCurve.X25519 => ECDiffieHellman.Create(ECCurve.CreateFromFriendlyName("X25519")),
                _ => throw new ArgumentOutOfRangeException(nameof(curve))
            };
        }

        public static (byte[] EphemeralPublicKey, byte[] SharedSecret) DeriveEphemeral(
            ClassicKemCurve curve,
            byte[] recipientPublicKeySpki)
        {
            using var ephemeral = Create(curve);
            using var recipient = ECDiffieHellman.Create();
            recipient.ImportSubjectPublicKeyInfo(recipientPublicKeySpki, out _);

            var shared = ephemeral.DeriveKeyFromHash(recipient.PublicKey, HashAlgorithmName.SHA256);
            var pub = ephemeral.ExportSubjectPublicKeyInfo();
            return (pub, shared);
        }

        public static byte[] DeriveWithPrivate(
            byte[] privateKeyPkcs8,
            byte[] ephemeralPublicKeySpki)
        {
            using var privateEcdh = ECDiffieHellman.Create();
            privateEcdh.ImportPkcs8PrivateKey(privateKeyPkcs8, out _);
            using var ephemeral = ECDiffieHellman.Create();
            ephemeral.ImportSubjectPublicKeyInfo(ephemeralPublicKeySpki, out _);
            return privateEcdh.DeriveKeyFromHash(ephemeral.PublicKey, HashAlgorithmName.SHA256);
        }

        public static byte[] ExportPublicSpki(ECDiffieHellman key) => key.ExportSubjectPublicKeyInfo();

        public static byte[] ExportPrivatePkcs8(ECDiffieHellman key) => key.ExportPkcs8PrivateKey();
    }
}
