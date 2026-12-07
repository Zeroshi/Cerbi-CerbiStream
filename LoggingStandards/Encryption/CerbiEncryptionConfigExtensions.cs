using CerbiStream.Logging.Configuration;
using Microsoft.Extensions.Configuration;
using System;
using static CerbiStream.Interfaces.IEncryptionTypeProvider;

namespace CerbiStream.Extensions
{
    public static class CerbiStreamOptionExtensions
    {
        public static CerbiStreamOptions WithEncryptionFromConfiguration(
            this CerbiStreamOptions options,
            IConfiguration config)
        {
            var mode = config["Cerbi:Encryption:Mode"];
            if (!string.IsNullOrWhiteSpace(mode))
            {
                var parsed = mode.Trim().ToLowerInvariant() switch
                {
                    "none" or "off" or "disabled" => EncryptionType.None,
                    "base64" => EncryptionType.Base64,
                    "aes" or "aes128" or "aes256" => EncryptionType.AES,
                    "aes256gcm" or "aes-256-gcm" or "gcm" => EncryptionType.AES256GCM,
                    _ => (EncryptionType?)null
                };
                if (parsed.HasValue)
                    options.WithEncryptionMode(parsed.Value);
            }

            var keyBase64 = config["Cerbi:Encryption:Key"];
            var ivBase64 = config["Cerbi:Encryption:IV"];

            if (!string.IsNullOrEmpty(keyBase64) && !string.IsNullOrEmpty(ivBase64))
            {
                var key = Convert.FromBase64String(keyBase64);
                var iv = Convert.FromBase64String(ivBase64);
                options.WithEncryptionKey(key, iv);
            }
            else if (!string.IsNullOrEmpty(keyBase64)
                     && (options.EncryptionMode == EncryptionType.AES256GCM
                         || string.Equals(mode, "aes256gcm", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(mode, "aes-256-gcm", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(mode, "gcm", StringComparison.OrdinalIgnoreCase)))
            {
                options.WithEncryptionKey(Convert.FromBase64String(keyBase64));
            }

            return options;
        }
    }
}
