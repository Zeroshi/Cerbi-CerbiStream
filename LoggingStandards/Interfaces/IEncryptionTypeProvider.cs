using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CerbiStream.Interfaces
{
    public interface IEncryptionTypeProvider
    {
        public enum EncryptionType
        {
            None,
            Base64,
            /// <summary>Legacy AES-128-CBC with static IV (kept for backward compatibility).</summary>
            AES,
            /// <summary>Recommended: AES-256-GCM with versioned envelope (crypto-agile).</summary>
            AES256GCM
        }

    }
}
