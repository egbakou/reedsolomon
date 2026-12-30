# Changelog

## 2.0.0 (December 30, 2026)

A rewrite with a new API for .NET 10 and later. The parity bytes have not changed, so
shards written by version 1 stay readable.

- One class, `ReedSolomonCodec`, that any number of threads can share.
- GFNI, AVX-512, AVX2, SSSE3, and ARM NEON instead of plain C#.
- Encode, decode, rebuild, and verify streams of any size in constant memory.
- `Update` replaces one data shard without reading the others.
- `Reconstruct` can rebuild only the lost shards you choose, into arrays you reuse.

### Migrating from version 1

| Version 1 | Version 2 |
|---|---|
| `ReedSolomon.Create(dataShards, parityShards)` | `new ReedSolomonCodec(dataShards, parityShards)` |
| `EncodeParity(shards, offset, byteCount)` | `Encode(shards)` |
| `IsParityCorrect(shards, offset, byteCount)` | `Verify(shards)` |
| `DecodeMissing(shards, shardPresent, offset, byteCount)` | `Reconstruct(shards)` |

- Set lost shards to `[]` or `null`. There is no `shardPresent` argument, and an array that is
  not empty counts as present.
- The methods work on whole arrays. If you used `offset` and `byteCount`, copy that part
  into its own arrays first.
- Restore version 1 files with `Reconstruct` and `Join`, not with `DecodeAsync`, which
  can return wrong data for them without an error. The version 1 sample program also put
  the file size in the first 4 bytes.

## 1.x

Encoding, verification, and reconstruction in memory, for .NET Standard 2.1.
