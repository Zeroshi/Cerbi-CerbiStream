using System.Security.Cryptography;

namespace CerbiStream.PostQuantum.Crypto
{
    internal static class HybridHkdf
    {
        public static byte[] DeriveKek(ReadOnlySpan<byte> classicSecret, ReadOnlySpan<byte> pqSecret, int length = 32)
        {
            var ikm = new byte[classicSecret.Length + pqSecret.Length];
            classicSecret.CopyTo(ikm);
            pqSecret.CopyTo(ikm.AsSpan(classicSecret.Length));
            try
            {
                return HKDF.DeriveKey(
                    HashAlgorithmName.SHA256,
                    ikm,
                    length,
                    salt: null,
                    info: "CerbiStream-Hybrid-KEM-v1"u8.ToArray());
            }
            finally
            {
                CryptographicOperations.ZeroMemory(ikm);
            }
        }

        public static byte[] DeriveKekClassicOnly(ReadOnlySpan<byte> classicSecret, int length = 32)
        {
            return HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                classicSecret.ToArray(),
                length,
                salt: null,
                info: "CerbiStream-Classic-KEM-v1"u8.ToArray());
        }
    }
}
