---
description: "Domain, sync engine, chunking, cryptography, and conflict rules for SaveLink.Core"
applyTo: "src/SaveLink.Core/**/*.cs"
---

# SaveLink.Core Rules

## Architecture Purity
- Forbidden namespaces: `Microsoft.Maui.*`, `Android.*`, `Windows.*`, `Microsoft.AspNetCore.*`, `SQLite.*`.
- Expose platform capabilities strictly via interfaces (`ISecureKeyStore`, `ITransportRouter`, `IFileMetadataRepository`).

## Chunking & Memory
- Default chunk size: `131072` bytes (128KB), configurable between 64KB and 256KB.
- Rent buffers with `ArrayPool<byte>.Shared.Rent(size)` and always return inside `finally` with `clearArray: true`.
- Compute SHA-256 per chunk and full-file SHA-256 via `IncrementalHash` / `SHA256.HashDataAsync`.

## Security & Pairing
- Encrypt every chunk payload with `System.Security.Cryptography.AesGcm` (256-bit key, 12-byte random nonce per chunk, 16-byte tag).
- Wire format for encrypted payload: `[Nonce:12B][Tag:16B][Ciphertext:NB]`.
- Key exchange uses `ECDiffieHellman` (NIST P-256) + `HKDF` (SHA-256).

## Sync, Conflicts & Trash
- Conflict detection uses `VectorClock` (`Dictionary<Guid, long>`).
- Conflict resolution strategy is strictly **Keep Both**: keep newest `LastModifiedUtc` with original name; rename older/divergent version to `<name>_conflito_<DeviceName>_<yyyyMMdd_HHmmss><ext>`.
- Deletions propagate as `DeleteTombstoneMessage` and move physical files to `.savelink_trash` (7-day retention).
- Ignore rules must always exclude `.savelink_trash/**`, `*.part`, `*-wal`, `*-shm`, plus rules parsed from `.savelinkignore`.