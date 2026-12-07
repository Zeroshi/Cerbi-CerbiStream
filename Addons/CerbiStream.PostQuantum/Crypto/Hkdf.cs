using System.Security.Cryptography;

namespace CerbiStream.PostQuantum.Crypto
{
    internal static class HybridHkdf
    {
        private static readonly byte[] HybridInfo = "CerbiStream-Hybrid-KEM-v1"u8.ToArray();
        private static readonly byte[] ClassicInfo = "CerbiStream-Classic-KEM-v1"u8.ToArray();

        public static byte[] DeriveKek(ReadOnlySpan<byte> classicSecret, ReadOnlySpan<byte> pqSecret, int length = 32)
        {
            var ikm = new byte[classicSecret.Length + pqSecret.Length];
            classicSecret.CopyTo(ikm);
            pqSecret.CopyTo(ikm.AsSpan(classicSecret.Length));
            try
            {
                return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, length, salt: null, info: HybridInfo);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(ikm);
            }
        }

        public static byte[] DeriveKekClassicOnly(ReadOnlySpan<byte> classicSecret, int length = 32)
        {
            var ikm = classicSecret.ToArray();
            try
            {
                return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, length, salt: null, info: ClassicInfo);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(ikm);
            }
        }
    }
}
