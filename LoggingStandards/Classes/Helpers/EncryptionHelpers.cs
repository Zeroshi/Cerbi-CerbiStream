using System;
using System.Security.Cryptography;
using System.Text;

namespace CerbiStream.Helpers
{
    public static class EncryptionHelpers
    {
        /// <summary>
        /// Generates a secure random 16-byte key for legacy AES-128-CBC.
        /// Prefer <see cref="GenerateRandomKey256"/> for new deployments.
        /// </summary>
        public static byte[] GenerateRandomKey() => RandomNumberGenerator.GetBytes(16);

        /// <summary>
        /// Generates a secure random 32-byte key for AES-256-GCM.
        /// </summary>
        public static byte[] GenerateRandomKey256() => RandomNumberGenerator.GetBytes(32);

        /// <summary>
        /// Generates a secure random 16-byte IV for legacy AES-CBC.
        /// AES-256-GCM uses a fresh per-message nonce internally; callers should not reuse static IVs.
        /// </summary>
        public static byte[] GenerateRandomIV() => RandomNumberGenerator.GetBytes(16);

        /// <summary>
        /// Generates a secure random 12-byte nonce suitable for AES-GCM.
        /// </summary>
        public static byte[] GenerateRandomNonce12() => RandomNumberGenerator.GetBytes(12);

        /// <summary>
        /// Encodes a byte array as a Base64 string.
        /// </summary>
        public static string ToBase64(byte[] input) => Convert.ToBase64String(input);

        /// <summary>
        /// Decodes a Base64 string to a byte array.
        /// </summary>
        public static byte[] FromBase64(string base64) => Convert.FromBase64String(base64);

        /// <summary>
        /// Generates a debug key/IV with a warning. Intended for development only.
        /// </summary>
        public static (byte[] Key, byte[] IV) GetInsecureDefaultKeyPair()
        {
            const string keyStr = "CerbiDefaultKey1";  // 16 chars
            const string ivStr = "CerbiDefaultIV__";  // 16 chars

            var key = Encoding.ASCII.GetBytes(keyStr);
            var iv = Encoding.ASCII.GetBytes(ivStr);

            if (key.Length != 16 || iv.Length != 16)
                throw new InvalidOperationException("Fallback key/IV must be exactly 16 bytes for AES-128.");

            return (key, iv);
        }
    }
}
