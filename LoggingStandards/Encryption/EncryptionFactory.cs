using CerbiClientLogging.Implementations;
using CerbiClientLogging.Interfaces;
using CerbiStream.Logging.Configuration;
using System;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace CerbiStream.Encryption
{
    public static class EncryptionFactory
    {
        public static IEncryption GetEncryption(CerbiStreamOptions options)
        {
            return options.EncryptionMode switch
            {
                EncryptionType.None => new NoOpEncryption(),
                EncryptionType.Base64 => new EncryptionImplementation(true, EncryptionType.Base64),
                EncryptionType.AES => CreateAesEncryption(options),
                EncryptionType.AES256GCM => CreateAes256GcmEncryption(options),
                _ => new NoOpEncryption()
            };
        }

        private static IEncryption CreateAesEncryption(CerbiStreamOptions options)
        {
            var key = options.EncryptionKey;
            var iv = options.EncryptionIV;

            // Production behavior: require explicit key/iv when AES is selected
            if (key == null || iv == null)
                throw new InvalidOperationException("AES encryption requires explicit 16-byte key and IV. Configure options.WithEncryptionKey(key, iv).");

            if (key.Length != 16 || iv.Length != 16)
                throw new InvalidOperationException("AES encryption requires 16-byte key and IV for AES-128.");

            return new AesEncryption(key, iv);
        }

        private static IEncryption CreateAes256GcmEncryption(CerbiStreamOptions options)
        {
            if (options.KeyEncapsulation != null)
                return new Aes256GcmEncryption(options.KeyEncapsulation);

            var key = options.EncryptionKey;
            if (key == null)
                throw new InvalidOperationException("AES-256-GCM requires a 32-byte key (WithEncryptionKey) or a KeyEncapsulation provider.");

            if (key.Length != 32)
                throw new InvalidOperationException("AES-256-GCM requires a 32-byte key.");

            return new Aes256GcmEncryption(key);
        }
    }
}
