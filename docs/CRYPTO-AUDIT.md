# Cryptographic audit (CerbiStream)

**Date:** 2026-12-07  
**Scope:** CerbiStream core and destination add-ons on `master` (3.0.0 package split)  
**Purpose:** Inventory every cryptographic use, flag weaknesses and quantum-vulnerable primitives, and ground the post-quantum–ready work.

Wording note: this document describes readiness for NIST FIPS 203/204 algorithms. It does **not** claim quantum-proof, unbreakable, certified, FIPS-validated, or CNSA-compliant status.

## Summary

| Area | Finding | Severity |
|------|---------|----------|
| Payload encryption (`AesEncryption`) | AES via `Aes.Create()` defaults (**CBC + PKCS7**), **16-byte key = AES-128**, **static reuse of caller IV** across messages | High (weak today) |
| Payload encryption (`EncryptionImplementation` AES path) | **Hard-coded** 16-byte key/IV `"1234567890123456"`; same CBC-128 pattern | Critical (dev/demo only, but shipped) |
| Helpers | `GenerateRandomKey`/`IV` produce **16 bytes**; `GetInsecureDefaultKeyPair` hard-codes `"CerbiDefaultKey1"` / `"CerbiDefaultIV__"` | High / intentional insecure |
| Encoding “encryption” | `Base64` mode is **encoding, not encryption** | Medium (misuse risk) |
| Hashing | SHA-256 for governance policy evidence / summary identity | OK |
| Signing | None in library prior to PostQuantum add-on | — |
| Randomness | `RandomNumberGenerator.GetBytes` for key/IV helpers | OK |
| Key wrap / KEM | None (static DEK + static IV) | High (no per-message wrap) |
| TLS / sinks | Default `HttpClient` (OS TLS); no custom `SslProtocols`, no cert pinning, no deliberate TLS downgrade | Low (rely on platform defaults) |
| Quantum-vulnerable asymmetric | None in use today (no RSA/ECDH/ECDSA yet). Planned hybrid wrap uses classical ECDH/X25519 **plus** ML-KEM so classical-only is not the long-term wrap story | Info |

## Payload encryption

### `AesEncryption` (`LoggingStandards/Encryption/AesEncryption.cs`)

| Property | Value |
|----------|-------|
| Algorithm | AES (`System.Security.Cryptography.Aes`) |
| Mode | **CBC** (default of `Aes.Create()`; mode never set explicitly) |
| Padding | PKCS7 (default) |
| Key size | **128-bit** when configured via factory (`key.Length == 16` required) |
| IV | Caller-supplied; factory requires **16 bytes**; **same IV reused for every Encrypt call** |
| Integrity | **None** (CBC without MAC / AEAD) |
| Output | Base64 ciphertext only (no algorithm version header) |
| Key wrap / KDF | None |

**Flags:** AES-128; CBC without MAC; static IV reuse → confidentiality under message repetition / malleability risk.

### `EncryptionImplementation` AES branch

| Property | Value |
|----------|-------|
| Key / IV | **Hard-coded** UTF-8 `"1234567890123456"` |
| Mode / padding | Same CBC defaults as above |
| Purpose | Legacy/demo path when `EncryptionType.AES` is used without `AesEncryption` |

**Flags:** hard-coded keys (critical if ever used outside tests).

### Factory / options

- `EncryptionFactory` supports `None`, `Base64`, `AES` (legacy CBC-128).
- `WithEncryptionKey(key, iv)` stores static key+IV on options.
- Config extension reads Base64 key/IV from `Cerbi:Encryption:*`.

### File rotation

`EncryptedFileRotator` encrypts whole file contents via injected `IEncryption` (inherits whatever mode is configured). No additional crypto.

## Hashing

| Location | Algorithm | Use |
|----------|-----------|-----|
| `GovernanceRuntimeAdapter` | SHA-256 (`SHA256.HashData`) | Stable hash of active governance profile evidence |
| `GovernanceSummaryAccumulator` | SHA-256 | Hex digest of string identity values |

No MD5 or SHA-1 usage found.

## Signing

No digital signatures of log batches or audit records in core or destination add-ons prior to the PostQuantum work.

## Randomness

`EncryptionHelpers.GenerateRandomKey` / `GenerateRandomIV` use `RandomNumberGenerator.GetBytes` (CSPRNG). Length is fixed at 16 bytes (AES-128 era).

## TLS / outbound sinks

| Component | TLS behavior |
|-----------|--------------|
| `HttpMessageSender` | `new HttpClient()` or caller-supplied handler — **platform default TLS** (typically TLS 1.2+) |
| `GovernanceSummaryHttpShipper` | `new HttpClient { Timeout = 5s }` — platform defaults |
| AWS / Azure / GCP / RabbitMQ / Datadog / App Insights / OTel add-ons | Vendor SDK HTTP stacks; CerbiStream does not override `SslProtocols` or certificate validation |

**Flags:** no explicit minimum TLS version in CerbiStream code; no certificate pinning. Not a CerbiStream-specific downgrade, but outbound trust is entirely framework/SDK default.

## Quantum considerations

- Symmetric AES-128 has a reduced effective security margin against Grover-style search relative to AES-256; AES-256-GCM is the recommended payload mode going forward.
- No RSA, ECDH, or ECDSA key exchange/signing is present in the audited tree today.
- Any future classical-only key wrap (ECDH-P256 / X25519 alone) would be quantum-vulnerable for the wrap step; hybrid design pairs classical ECDH with ML-KEM-768 (NIST FIPS 203) and optional ML-DSA-65 (FIPS 204) for tamper evidence.

## Out of scope / non-crypto

- Base64 “encryption” mode
- PII redaction / governance (policy, not cryptography)
- `System.Security.Cryptography.ProtectedData` package reference (DPAPI helper dependency; no direct Protect/Unprotect call sites found in core logging path)

## Remediation direction (this PR)

1. Recommend **AES-256-GCM** with a **versioned, algorithm-tagged envelope**; keep legacy CBC-128 decryptable.
2. Optional **hybrid KEM** wrap of data keys (ECDH-P256 or X25519 + ML-KEM-768) in `CerbiStream.PostQuantum`.
3. Optional **ML-DSA-65** batch/audit signing + verify helper.
4. Crypto agility: algorithms chosen by configuration and recorded in the envelope header.
