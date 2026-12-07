namespace CerbiStream.Encryption
{
    /// <summary>
    /// Stable algorithm identifiers recorded in versioned crypto envelopes.
    /// New values can be added without breaking existing envelopes.
    /// </summary>
    public static class CryptoAlgorithms
    {
        public const string Aes128CbcPkcs7 = "AES-128-CBC-PKCS7";
        public const string Aes256Gcm = "AES-256-GCM";

        public const string KeyWrapNone = "none";
        public const string KeyWrapEcdhP256 = "ecdh-p256";
        public const string KeyWrapX25519 = "x25519";
        public const string KeyWrapHybridEcdhP256MlKem768 = "hybrid-ecdh-p256-mlkem768";
        public const string KeyWrapHybridX25519MlKem768 = "hybrid-x25519-mlkem768";

        public const string SignatureMlDsa65 = "ML-DSA-65";
    }
}
