# <img src="./assets/logo.png" alt="Icon" width="60" /> ReedSolomon.NET

[![NuGet](https://img.shields.io/nuget/v/ReedSolomon.NET.svg?label=NuGet)](https://www.nuget.org/packages/ReedSolomon.NET/) [![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Lose disks, servers, or files, and still get your data back.** Fast Reed-Solomon erasure
coding for .NET 10 and later.

<img src="./assets/overview.svg" alt="A 1 GB file is encoded into 4 data and 2 parity shards of 250 MB on 6 disks. Two disks fail, and the file is restored from the other four shards." width="100%" />

Reed-Solomon adds **M parity shards** to **K data shards**. Any K of the K + M shards are
enough to restore the data. Backblaze, MinIO, and most distributed storage systems use it.
It also protects backups, and transfers over networks that lose data.

## Why ReedSolomon.NET

- **Fast.** It encodes 157 GiB/s on a 4-core AMD EPYC server, 26.6 GiB/s on an Apple M1, and
  18.2 GiB/s on a Ryzen 5 laptop. [See all results](#performance).
- **Only C#.** No native library to build or ship. It picks the best instructions of the CPU:
  GFNI, AVX-512, AVX2, SSSE3, or ARM NEON.
- **Files of any size.** The streaming methods use constant memory.
- **Little garbage.** `Encode`, `Verify`, and `Update` allocate nothing on one core, and
  `Reconstruct` can write into your own arrays.
- **Works with Go.** Shards from [klauspost/reedsolomon](https://github.com/klauspost/reedsolomon)
  with its default settings can be rebuilt here, and the other way around.

## Get started

```
dotnet add package ReedSolomon.NET
```

```csharp
using ReedSolomon.NET;

var codec = new ReedSolomonCodec(dataShards: 10, parityShards: 4);

byte[][] shards = codec.Split(data);   // 10 data shards and 4 empty parity shards
codec.Encode(shards);                  // fills the parity shards

shards[2] = [];                        // lose up to 4 shards
shards[7] = [];

codec.Reconstruct(shards);             // rebuilds them
byte[] restored = codec.Join(shards, data.Length);
```

Read the [guide](doc/guide.md) before you store real data. It covers shard counts,
checksums, and options.

## Files of any size

The streaming methods use constant memory, whatever the size of the input.

```csharp
// One stream per shard: 10 data, then 4 parity.
long length = await codec.EncodeAsync(source, shardStreams);

// Later, with null for each lost shard:
await codec.DecodeAsync(shardStreams, destination, length);
```

The shards carry no metadata. Store the returned length, the shard counts, the chunk
size, and a checksum per shard next to them.

## Performance

GiB of data per second with 10 + 4 shards: 1 MB each in memory, and 256 KB chunks for the
streams. The EPYC and the Cobalt 100 are Azure servers with 4 cores, the M1 is a Mac mini with
8, and the Ryzen is a laptop with 6.

| | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---:|---:|---:|---:|
| `Encode`, all cores | 157 GiB/s | 95.5 GiB/s | 26.6 GiB/s | 18.2 GiB/s | 17.9 GiB/s |
| `Encode`, one core | 52.9 GiB/s | 26.9 GiB/s | 9.78 GiB/s | 9.54 GiB/s | 4.94 GiB/s |
| `Verify`, all cores | 40.7 GiB/s | 28.5 GiB/s | 16.8 GiB/s | 7.77 GiB/s | 9.34 GiB/s |
| `Reconstruct` into your own arrays, 4 lost shards | 154 GiB/s | 94.9 GiB/s | 26.2 GiB/s | 17.2 GiB/s | 17.8 GiB/s |
| `EncodeAsync`, 256 MB file | 9.64 GiB/s | 8.61 GiB/s | 7.79 GiB/s | 2.21 GiB/s | 4.43 GiB/s |
| `DecodeAsync`, 256 MB file, 2 lost shards | 11.3 GiB/s | 10.9 GiB/s | 10.8 GiB/s | 2.77 GiB/s | 5.34 GiB/s |

The values do not count the parity. Everything is in memory, and disks and networks are
usually slower than the codec. [Benchmarks](doc/benchmarks.md) explains how to repeat the
measurements, and has a page for each machine that also shows the memory use.

<details>
<summary>Machines</summary>

| In the tables | Machine | Cores / threads | Memory | Instructions used |
|---|---|---:|---:|---|
| EPYC 9V45, GFNI | [Azure `Standard_D8als_v7`, AMD EPYC 9V45](doc/benchmarks/azure-standard-d8als-v7.md) | 4 / 8 | 16 GB | GFNI with AVX-512 |
| EPYC 9V45, AVX2 | [Same machine, GFNI off](doc/benchmarks/azure-standard-d8als-v7.md#avx2) | 4 / 8 | 16 GB | AVX2 |
| Apple M1 | [Mac mini](doc/benchmarks/apple-m1.md) | 8 / 8 | 16 GB | NEON |
| Ryzen 5 4500U | [Windows laptop](doc/benchmarks/amd-ryzen-5-4500u.md) | 6 / 6 | 16 GB | AVX2 |
| Cobalt 100 | [Azure `Standard_D4pls_v6`](doc/benchmarks/azure-standard-d4pls-v6.md) | 4 / 4 | 8 GB | NEON |

</details>

<details>
<summary>Encode, all cores</summary>

Shards that fit in the CPU caches are the fastest. How large they can be depends on the CPU: 1 MB
is still fast on the EPYC, but not on the Ryzen. Beyond that, the memory is the limit. Very small
shards run on one core.

| Data + parity | Shard size | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 55.4 GiB/s | 23.6 GiB/s | 9.63 GiB/s | 12.1 GiB/s | 4.66 GiB/s |
| 10 + 4 | 64 KB | 95.1 GiB/s | 58.6 GiB/s | 16.4 GiB/s | 27.7 GiB/s | 15.4 GiB/s |
| 10 + 4 | 1 MB | 157 GiB/s | 95.5 GiB/s | 26.6 GiB/s | 18.2 GiB/s | 17.9 GiB/s |
| 10 + 4 | 4 MB | 53.5 GiB/s | 44.3 GiB/s | 22.5 GiB/s | 20.2 GiB/s | 16.1 GiB/s |
| 10 + 4 | 16 MB | 36.1 GiB/s | 33.8 GiB/s | 24.3 GiB/s | 20.5 GiB/s | 16.0 GiB/s |
| 4 + 2 | 1 MB | 174 GiB/s | 142 GiB/s | 41.1 GiB/s | 37.3 GiB/s | 31.3 GiB/s |
| 17 + 3 | 1 MB | 168 GiB/s | 117 GiB/s | 34.5 GiB/s | 23.1 GiB/s | 22.1 GiB/s |
| 32 + 16 | 1 MB | 24.9 GiB/s | 16.5 GiB/s | 9.43 GiB/s | 8.41 GiB/s | 4.21 GiB/s |
| 64 + 4 | 4 MB | 41.3 GiB/s | 40.9 GiB/s | 29.2 GiB/s | 27.9 GiB/s | 17.0 GiB/s |
| 128 + 128 | 1 KB | 5.27 GiB/s | 2.56 GiB/s | 0.89 GiB/s | 1.32 GiB/s | 0.55 GiB/s |

</details>

<details>
<summary>Encode, one core</summary>

| Data + parity | Shard size | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 54.9 GiB/s | 23.6 GiB/s | 9.22 GiB/s | 12.7 GiB/s | 4.70 GiB/s |
| 10 + 4 | 64 KB | 60.6 GiB/s | 28.1 GiB/s | 10.5 GiB/s | 14.4 GiB/s | 5.03 GiB/s |
| 10 + 4 | 1 MB | 52.9 GiB/s | 26.9 GiB/s | 9.78 GiB/s | 9.54 GiB/s | 4.94 GiB/s |
| 10 + 4 | 4 MB | 33.0 GiB/s | 13.6 GiB/s | 9.22 GiB/s | 9.63 GiB/s | 4.95 GiB/s |
| 10 + 4 | 16 MB | 19.0 GiB/s | 10.1 GiB/s | 9.55 GiB/s | 8.18 GiB/s | 4.59 GiB/s |
| 4 + 2 | 1 MB | 57.4 GiB/s | 44.5 GiB/s | 16.9 GiB/s | 12.2 GiB/s | 9.20 GiB/s |
| 17 + 3 | 1 MB | 54.2 GiB/s | 30.6 GiB/s | 12.3 GiB/s | 13.4 GiB/s | 6.21 GiB/s |
| 32 + 16 | 1 MB | 11.9 GiB/s | 5.20 GiB/s | 2.48 GiB/s | 2.87 GiB/s | 1.23 GiB/s |
| 64 + 4 | 4 MB | 20.6 GiB/s | 12.1 GiB/s | 9.46 GiB/s | 10.9 GiB/s | 4.69 GiB/s |
| 128 + 128 | 1 KB | 1.82 GiB/s | 0.77 GiB/s | 0.30 GiB/s | 0.42 GiB/s | 0.15 GiB/s |

</details>

<details>
<summary>Verify, all cores</summary>

`Verify` computes the parity again and compares it, so it is slower than `Encode`.

| Data + parity | Shard size | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 25.4 GiB/s | 15.3 GiB/s | 7.59 GiB/s | 8.79 GiB/s | 3.67 GiB/s |
| 10 + 4 | 64 KB | 41.4 GiB/s | 35.2 GiB/s | 8.80 GiB/s | 12.6 GiB/s | 8.78 GiB/s |
| 10 + 4 | 1 MB | 40.7 GiB/s | 28.5 GiB/s | 16.8 GiB/s | 7.77 GiB/s | 9.34 GiB/s |
| 10 + 4 | 4 MB | 24.5 GiB/s | 21.2 GiB/s | 16.9 GiB/s | 9.72 GiB/s | 9.59 GiB/s |
| 10 + 4 | 16 MB | 23.1 GiB/s | 19.4 GiB/s | 17.6 GiB/s | 10.4 GiB/s | 9.04 GiB/s |
| 4 + 2 | 1 MB | 37.6 GiB/s | 36.1 GiB/s | 19.7 GiB/s | 12.2 GiB/s | 11.4 GiB/s |
| 17 + 3 | 1 MB | 51.9 GiB/s | 41.7 GiB/s | 24.7 GiB/s | 14.7 GiB/s | 13.6 GiB/s |
| 32 + 16 | 1 MB | 13.3 GiB/s | 10.6 GiB/s | 7.49 GiB/s | 5.19 GiB/s | 3.16 GiB/s |
| 64 + 4 | 4 MB | 35.6 GiB/s | 33.9 GiB/s | 27.6 GiB/s | 23.5 GiB/s | 13.1 GiB/s |
| 128 + 128 | 1 KB | 3.19 GiB/s | 1.96 GiB/s | 0.74 GiB/s | 0.93 GiB/s | 0.28 GiB/s |

</details>

<details>
<summary>Rebuild lost shards, all cores</summary>

With `Reconstruct(shards, rebuilt)`, which writes into your own arrays. Fewer lost shards mean
less work. On the EPYC with GFNI, one lost shard of 64 KB is still slower than two, because
it is too little work to divide between cores.

| Data + parity | Shard size | Lost shards | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 29.4 GiB/s | 17.4 GiB/s | 8.12 GiB/s | 9.22 GiB/s | 4.13 GiB/s |
| 10 + 4 | 64 KB | 1 data | 70.3 GiB/s | 108 GiB/s | 31.1 GiB/s | 54.9 GiB/s | 35.2 GiB/s |
| 10 + 4 | 64 KB | 4 data | 90.3 GiB/s | 58.7 GiB/s | 16.5 GiB/s | 26.1 GiB/s | 14.4 GiB/s |
| 10 + 4 | 64 KB | 1 parity | 70.7 GiB/s | 110 GiB/s | 34.2 GiB/s | 53.9 GiB/s | 35.9 GiB/s |
| 10 + 4 | 64 KB | 1 data + 1 parity | 98.9 GiB/s | 81.8 GiB/s | 24.1 GiB/s | 39.5 GiB/s | 26.1 GiB/s |
| 10 + 4 | 1 MB | 1 data | 213 GiB/s | 220 GiB/s | 61.7 GiB/s | 35.5 GiB/s | 49.7 GiB/s |
| 10 + 4 | 1 MB | 4 data | 154 GiB/s | 94.9 GiB/s | 26.2 GiB/s | 17.2 GiB/s | 17.8 GiB/s |
| 10 + 4 | 16 MB | 1 data | 43.9 GiB/s | 45.4 GiB/s | 38.0 GiB/s | 31.8 GiB/s | 35.3 GiB/s |
| 10 + 4 | 16 MB | 4 data | 36.4 GiB/s | 34.1 GiB/s | 24.4 GiB/s | 20.6 GiB/s | 16.0 GiB/s |
| 5 + 2 | 1 MB | 2 data | 183 GiB/s | 136 GiB/s | 39.6 GiB/s | 36.2 GiB/s | 30.5 GiB/s |
| 17 + 3 | 1 MB | 3 data | 168 GiB/s | 112 GiB/s | 33.7 GiB/s | 23.0 GiB/s | 22.2 GiB/s |
| 32 + 16 | 1 MB | 1 data | 111 GiB/s | 113 GiB/s | 37.1 GiB/s | 30.7 GiB/s | 51.4 GiB/s |
| 32 + 16 | 1 MB | 16 data | 24.9 GiB/s | 16.5 GiB/s | 9.37 GiB/s | 8.40 GiB/s | 4.16 GiB/s |

`Reconstruct(shards)` creates new arrays for the lost shards. What that costs depends on the
system, and it varies between runs, most of all on Windows:

| Data + parity | Shard size | Lost shards | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 25.4 GiB/s | 15.4 GiB/s | 7.32 GiB/s | 8.38 GiB/s | 3.81 GiB/s |
| 10 + 4 | 64 KB | 1 data | 66.1 GiB/s | 94.3 GiB/s | 28.0 GiB/s | 38.1 GiB/s | 33.3 GiB/s |
| 10 + 4 | 64 KB | 4 data | 62.6 GiB/s | 46.9 GiB/s | 13.1 GiB/s | 15.9 GiB/s | 14.3 GiB/s |
| 10 + 4 | 64 KB | 1 parity | 63.5 GiB/s | 96.9 GiB/s | 28.3 GiB/s | 38.6 GiB/s | 32.5 GiB/s |
| 10 + 4 | 64 KB | 1 data + 1 parity | 81.8 GiB/s | 71.0 GiB/s | 19.3 GiB/s | 25.7 GiB/s | 23.0 GiB/s |
| 10 + 4 | 1 MB | 1 data | 65.9 GiB/s | 66.5 GiB/s | 45.8 GiB/s | 15.3 GiB/s | 27.9 GiB/s |
| 10 + 4 | 1 MB | 4 data | 36.4 GiB/s | 31.9 GiB/s | 17.4 GiB/s | 11.8 GiB/s | 9.44 GiB/s |
| 10 + 4 | 16 MB | 1 data | 42.3 GiB/s | 43.5 GiB/s | 35.3 GiB/s | 30.9 GiB/s | 31.5 GiB/s |
| 10 + 4 | 16 MB | 4 data | 33.2 GiB/s | 30.9 GiB/s | 20.7 GiB/s | 18.8 GiB/s | 14.5 GiB/s |
| 5 + 2 | 1 MB | 2 data | 14.3 GiB/s | 14.6 GiB/s | 23.8 GiB/s | 3.54 GiB/s | 11.1 GiB/s |
| 17 + 3 | 1 MB | 3 data | 39.4 GiB/s | 41.3 GiB/s | 25.1 GiB/s | 15.7 GiB/s | 12.3 GiB/s |
| 32 + 16 | 1 MB | 1 data | 90.6 GiB/s | 74.6 GiB/s | 34.6 GiB/s | 27.9 GiB/s | 36.9 GiB/s |
| 32 + 16 | 1 MB | 16 data | 12.0 GiB/s | 9.96 GiB/s | 7.93 GiB/s | 6.07 GiB/s | 3.47 GiB/s |

</details>

<details>
<summary>Update one shard</summary>

`Update` always runs on one core. The values count only the changed shard, so do not compare
them with the tables above.

| Data + parity | Shard size | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 11.9 GiB/s | 11.8 GiB/s | 5.31 GiB/s | 6.51 GiB/s | 3.01 GiB/s |
| 10 + 4 | 64 KB | 14.8 GiB/s | 15.4 GiB/s | 7.13 GiB/s | 9.07 GiB/s | 3.72 GiB/s |
| 10 + 4 | 1 MB | 12.0 GiB/s | 11.6 GiB/s | 6.17 GiB/s | 2.50 GiB/s | 3.20 GiB/s |
| 10 + 4 | 16 MB | 5.23 GiB/s | 5.18 GiB/s | 4.43 GiB/s | 1.86 GiB/s | 2.57 GiB/s |
| 17 + 3 | 1 MB | 13.8 GiB/s | 14.0 GiB/s | 7.89 GiB/s | 4.10 GiB/s | 4.55 GiB/s |
| 32 + 16 | 1 MB | 3.17 GiB/s | 3.13 GiB/s | 1.66 GiB/s | 0.61 GiB/s | 0.91 GiB/s |
| 64 + 4 | 1 MB | 10.6 GiB/s | 10.7 GiB/s | 6.30 GiB/s | 2.50 GiB/s | 2.92 GiB/s |

</details>

<details>
<summary>Streams</summary>

10 + 4 shards, on streams in memory, so this is the codec and the copying without a disk or a
network. `DecodeAsync` and `ReconstructAsync` replace two lost data shards. The values count
the whole file.

| Method | File | Chunk size | EPYC 9V45, GFNI | EPYC 9V45, AVX2 | Apple M1 | Ryzen 5 4500U | Cobalt 100 |
|---|---:|---:|---:|---:|---:|---:|---:|
| `EncodeAsync` | 16 MB | 64 KB | 9.77 GiB/s | 8.26 GiB/s | 6.44 GiB/s | 3.06 GiB/s | 4.25 GiB/s |
| `EncodeAsync` | 64 MB | 256 KB | 10.1 GiB/s | 9.36 GiB/s | 7.70 GiB/s | 2.13 GiB/s | 4.37 GiB/s |
| `EncodeAsync` | 256 MB | 256 KB | 9.64 GiB/s | 8.61 GiB/s | 7.79 GiB/s | 2.21 GiB/s | 4.43 GiB/s |
| `DecodeAsync` | 16 MB | 64 KB | 12.8 GiB/s | 12.0 GiB/s | 8.29 GiB/s | 4.01 GiB/s | 5.43 GiB/s |
| `DecodeAsync` | 64 MB | 256 KB | 12.1 GiB/s | 11.5 GiB/s | 10.5 GiB/s | 2.73 GiB/s | 5.57 GiB/s |
| `DecodeAsync` | 256 MB | 256 KB | 11.3 GiB/s | 10.9 GiB/s | 10.8 GiB/s | 2.77 GiB/s | 5.34 GiB/s |
| `ReconstructAsync` | 16 MB | 64 KB | 19.4 GiB/s | 18.1 GiB/s | 10.1 GiB/s | 7.38 GiB/s | 7.63 GiB/s |
| `ReconstructAsync` | 64 MB | 256 KB | 18.8 GiB/s | 17.2 GiB/s | 14.0 GiB/s | 3.90 GiB/s | 7.68 GiB/s |
| `ReconstructAsync` | 256 MB | 256 KB | 16.9 GiB/s | 15.8 GiB/s | 14.3 GiB/s | 4.09 GiB/s | 7.04 GiB/s |
| `VerifyAsync` | 16 MB | 64 KB | 13.4 GiB/s | 12.3 GiB/s | 7.14 GiB/s | 5.95 GiB/s | 4.81 GiB/s |
| `VerifyAsync` | 64 MB | 256 KB | 14.3 GiB/s | 11.8 GiB/s | 8.80 GiB/s | 2.89 GiB/s | 5.03 GiB/s |
| `VerifyAsync` | 256 MB | 256 KB | 13.7 GiB/s | 11.3 GiB/s | 9.10 GiB/s | 2.98 GiB/s | 4.76 GiB/s |

</details>

## All operations

| In memory (`byte[][]`) | Streams | What it does |
|---|---|---|
| `Encode` | `EncodeParityAsync` | Computes the parity of data that is already split |
| | `EncodeAsync` | Splits the data and computes the parity |
| `Verify` | `VerifyAsync` | Checks that parity matches the data |
| `Reconstruct` | `ReconstructAsync` | Rebuilds lost shards |
| `Reconstruct`, with your own arrays | `ReconstructAsync` | Rebuilds only the lost shards you choose |
| `ReconstructData` | | Rebuilds only the lost data shards |
| `Join` | `DecodeAsync` | Restores the original data |
| `Update` | | Replaces one data shard without reading the others |
| `Split` | | Cuts one buffer into shards, ready for `Encode` |

## Good to know

- **Share one codec.** An instance is safe to use from many threads at once, as long as
  each operation has its own buffers and streams.
- **Detect corruption yourself.** The codec rebuilds shards you mark as lost. It cannot
  tell which shard is corrupt, so keep a checksum per shard and treat a mismatch as a
  loss.
- **At most 256 shards**, data and parity together.

## More

- [Guide](doc/guide.md): shard counts, checksums, and options
- [How it works](doc/how-it-works.md)
- [Sample command-line tool](src/ReedSolomon.NET.Sample/README.md) that protects real files
- [Changelog](CHANGELOG.md), including how to migrate from version 1

## License

MIT. See [LICENSE](LICENSE).
