# CerbiStream.PostQuantum

Opt-in, crypto-agile helpers so CerbiStream is **post-quantum ready**: hybrid key encapsulation (classical ECDH-P256 or X25519 **plus** ML-KEM-768) and optional ML-DSA-65 signing for tamper evidence. Uses NIST FIPS 203/204 algorithms via .NET `System.Security.Cryptography` when `MLKem` / `MLDsa` are supported on the host.

This package does **not** claim quantum-proof, unbreakable, certified, FIPS-validated, or CNSA-compliant status.

## Install

```bash
dotnet add package CerbiStream
dotnet add package CerbiStream.PostQuantum
```

## Requirements

- Content encryption: AES-256-GCM is implemented in core (`WithAes256GcmEncryption`).
- ML-KEM / ML-DSA: available on **.NET 10+** (and via `Microsoft.Bcl.Cryptography` on net8/net9) **only when the OS crypto stack supports them** (e.g. OpenSSL 3.5+ on Linux, or Windows CNG with PQC). Runtime feature detection uses `MLKem.IsSupported` / `MLDsa.IsSupported`.
- If ML-KEM is unsupported, hybrid wrap **falls back to classical ECDH** with a clear diagnostic and **does not fail logging**.

## Docs

See [docs/POST-QUANTUM.md](https://github.com/Zeroshi/Cerbi-CerbiStream/blob/master/docs/POST-QUANTUM.md) and [docs/CRYPTO-AUDIT.md](https://github.com/Zeroshi/Cerbi-CerbiStream/blob/master/docs/CRYPTO-AUDIT.md).
