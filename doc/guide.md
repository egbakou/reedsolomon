# Guide

The [README](../README.md) shows the basic calls. This page covers what you need to
know before you store real data. The comments in your editor describe every method and
exception.

## Choosing the shard counts

A codec with K data shards and M parity shards survives the loss of any M shards, and
stores (K + M) / K times the data. K + M can be at most 256.

| K + M | Survives | Extra storage |
|---|---:|---:|
| 4 + 2 | 2 losses | 50 % |
| 10 + 4 | 4 losses | 40 % |
| 17 + 3 | 3 losses | 18 % |

10 + 4 is a good start. More parity costs more CPU time, because every byte is
multiplied once per parity shard. A larger K saves storage, but rebuilding one shard
reads K others.

Put each shard where it can fail alone: another disk, server, or zone. A place that
holds more than M shards can lose the data by itself.

## Shard order

The data shards come first, then the parity shards, all of the same length. In memory,
a lost shard is an empty array (`shards[2] = []`) or `null`. For streams it is `null`.

## Restore data with the methods that split it

`Split` and `EncodeAsync` place the data differently. Mixing them can return wrong data
without an error, because the codec cannot see how a shard was filled.

| Shards made by | Restore with |
|---|---|
| `Split`, then `Encode` | `Reconstruct`, then `Join` |
| `EncodeAsync` | `DecodeAsync`, with the same chunk size |
| `EncodeParityAsync`, for data that is already split | `ReconstructAsync` |

`Verify` and `Reconstruct`, in memory or on streams, work with all of them.

## Rebuild many shard sets

`Reconstruct(shards)` creates new arrays for the lost shards. To repair a whole disk, pass
your own arrays instead and reuse them for every set. For large shards that is
faster, on some systems [several times](../README.md#performance):

```csharp
var rebuilt = new byte[codec.TotalShards][];
rebuilt[2] = new byte[shardLength];     // only shard 2 is wanted, in this array

codec.Reconstruct(shards, rebuilt);     // shards is not modified
```

## What to store next to the shards

- The shard counts, the length of the original data, and the chunk size.
- A checksum per shard. The codec rebuilds the shards you mark as lost, but it cannot
  tell which one is corrupt. When a checksum does not match, treat that shard as lost.

## Streams

- You own the streams: the codec neither closes nor flushes them.
- A call holds `2 x ChunkSize x (K + M)` bytes, whatever the size of the data.
  `VerifyAsync` holds another `ChunkSize x M`.
- After an error or a cancellation, the outputs can hold part of the data.

## Options

| Option | Default | Change it when |
|---|---|---|
| `MaxDegreeOfParallelism` | all cores | A server already handles many requests at once: set 1 |
| `MaxCachedDecodeMatrices` | 1024 | Memory is tight. One matrix is kept per combination of lost shards |
| `ChunkSize` | 64 KB | Files are large and disks fast: try 256 KB to 1 MB. Decode with the size used to encode |
| `MaxConcurrentReads`, `MaxConcurrentWrites` | 1 | The shards are on remote storage |

The first two belong to the codec (`ReedSolomonOptions`), the others to each streaming
call (`ReedSolomonStreamOptions`):

```csharp
var codec = new ReedSolomonCodec(
    dataShards: 10,
    parityShards: 4,
    new ReedSolomonOptions { MaxDegreeOfParallelism = 1 });
await codec.VerifyAsync(shardStreams, new ReedSolomonStreamOptions { ChunkSize = 256 * 1024 });
```

`DecodeAsync` needs the `ChunkSize` that `EncodeAsync` used. With another one it can write
wrong data without an error, so store the chunk size with the shards.

Create one codec per pair of shard counts and share it. The constructor computes a
matrix, and the codec remembers how to rebuild the losses it has seen.
