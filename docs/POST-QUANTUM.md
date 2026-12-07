# Post-quantum ready cryptography

CerbiStream can be configured as **post-quantum ready**: content encryption uses AES-256-GCM, optional hybrid key encapsulation supports NIST FIPS 203 (ML-KEM-768), and optional signing supports NIST FIPS 204 (ML-DSA-65).

This documentation does **not** claim quantum-proof, unbreakable, certified, FIPS-validated, or CNSA-compliant status.

## Packages

| Package | Role |
|---------|------|
| **CerbiStream** (core) | AES-256-GCM, versioned `CS2.` envelopes, crypto-agility header fields, `IKeyEncapsulation` / `ILogPayloadSigner` hooks |
| **CerbiStream.PostQuantum** | Hybrid KEM (ECDH-P256 or X25519 + ML-KEM-768), ML-DSA-65 signer/verify helpers |

Legacy AES-128-CBC (`EncryptionType.AES`) remains available and decryptable for existing encrypted logs.

## Envelope format (crypto agility)

Encrypted payloads produced by AES-256-GCM look like:

```text
CS2.<base64(JSON)>
```

JSON fields (stable names; unknown `x` extensions are ignored by older readers):

| Field | Meaning |
|-------|---------|
| `v` | Envelope version (`2`) |
| `ce` | Content encryption algorithm id (`AES-256-GCM`) |
| `kw` | Key-wrap / KEM id (`none`, `ecdh-p256`, `x25519`, `hybrid-ecdh-p256-mlkem768`, …) |
| `n` / `c` / `t` | Nonce, ciphertext, GCM tag |
| `wk` / `wn` / `wt` | Wrapped DEK + wrap nonce/tag |
| `ke` / `kc` | Classic ephemeral public key / ML-KEM ciphertext |
| `diag` | Non-secret diagnostic (e.g. PQ unsupported fallback) |
| `x` | Extension map for future algorithms |

Legacy CBC outputs remain **raw Base64** (no `CS2.` prefix). `EnvelopeDecryptor` accepts both.

## Recommended setup (static AES-256-GCM)

```csharp
using CerbiStream.Helpers;
using CerbiStream.Logging.Configuration;

var key = EncryptionHelpers.GenerateRandomKey256();
builder.Logging.AddCerbiStream(o => o
    .WithAes256GcmEncryption()
    .WithEncryptionKey(key));
```

### Where encryption applies today

Payload encryption/signing run on the **queue `Logging` API** path (`CerbiClientLogging.Implementations.Logging`) and encrypted file rotation. The MEL `ILogger` / governance wrap-all path (`AddCerbiStream`) redacts and forwards to sinks; it does **not** currently encrypt console/sink output. Use the queue logging API (or file rotation with `IEncryption`) when you need encrypted payloads.

## Hybrid key encapsulation (opt-in)

```csharp
using CerbiStream.PostQuantum.Configuration;
using CerbiStream.PostQuantum.Crypto;

builder.Logging.AddCerbiStream(o => o
    .WithHybridPostQuantumEncryption(out var keys, ClassicKemCurve.EcdhP256));
// Persist keys.ClassicPrivateKeyPkcs8 / ClassicPublicKeySpki /
// MlKemDecapsulationKey / MlKemEncapsulationKey for decryptors.
```

### Runtime feature detection

- Uses `MLKem.IsSupported` (and `MLDsa.IsSupported` for signing).
- On Linux this typically needs **OpenSSL 3.5+**; on Windows, a PQC-capable CNG stack.
- Multi-targets `net8.0;net9.0;net10.0`. On net8/net9 the add-on references `Microsoft.Bcl.Cryptography` 10.x; PQ APIs still require OS support.
- If ML-KEM is unavailable, wrap **falls back to classical ECDH**, writes `diag` on the envelope, logs a clear stderr diagnostic, and **does not fail logging**.

Classical ECDH alone is quantum-vulnerable; prefer hybrid when `IsPostQuantumAvailable` is true.

## ML-DSA-65 signing (opt-in)

```csharp
using CerbiStream.PostQuantum.Crypto;

using var signer = MlDsaPayloadSigner.CreateNew();
if (signer.IsSupported)
{
    var record = signer.SignToAuditRecord(batchJson);
    // Verify against a trusted public key supplied independently of the record.
    var ok = MlDsaPayloadSigner.VerifyAuditRecord(record, signer.PublicKey.Span, out var reason);
}
```

`CreateNew()` never throws when ML-DSA is unsupported; check `IsSupported` before signing. When `WithMlDsaSigning` is configured, the queue logging path wraps payloads via `ILogPayloadSigner.WrapSignedPayload` (unsigned if the signer is unavailable — logging does not fail).

## Algorithm choice

Algorithms are selected by configuration (`WithAes256GcmEncryption`, hybrid options, signer) and **recorded in the envelope / audit header**, so new algorithms can be added without breaking the format.

## Measured per-log overhead (Stopwatch)

Captured by `CryptoOverheadMeasurementTests` on Linux (.NET 10, OpenSSL 3.0.13 — `MLKem.IsSupported=false`, so hybrid uses classical ECDH-P256 fallback). Payload ≈ 97 bytes JSON; 50 warmup + 500 iterations.

| Mode | ns / encrypt |
|------|----------------|
| No-op baseline | ~22 |
| Legacy AES-128-CBC (static IV) | ~6,000 |
| AES-256-GCM (static key) | ~8,100 |
| AES-256-GCM + hybrid wrap (classical fallback) | ~438,000 |
| ML-DSA-65 sign | n/a on this host |

Numbers are measured, not estimated; re-run the test on your hardware for local figures. Hybrid cost is dominated by ephemeral ECDH per message.

## Further reading

- [CRYPTO-AUDIT.md](CRYPTO-AUDIT.md) — inventory of pre-change crypto and weaknesses
- [DEPENDENCY-SPLIT.md](DEPENDENCY-SPLIT.md) — package layout including PostQuantum
