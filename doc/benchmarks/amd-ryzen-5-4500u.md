# AMD Ryzen 5 4500U

| | |
|---|---|
| Computer | Windows laptop |
| CPU | AMD Ryzen 5 4500U (Zen 2) |
| Cores | 6 cores, 6 threads |
| Memory | 16 GB DDR4 |
| Caches | per core 32 KB L1d and 512 KB L2; 8 MB L3 |
| System | Windows 11, .NET 10 |
| Instructions the CPU has | SSSE3, AVX2 |
| ReedSolomon.NET | 2.0.0 |

See [benchmarks](../benchmarks.md) for how to read the results.

## AVX2

### Encode and verify

`Encode` on one core allocates nothing.

| Data + parity | Shard size | `Encode`, 1 core | `Encode`, 6 cores | Allocated | `Verify`, 6 cores | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 12.7 GiB/s | 12.1 GiB/s | 0 B | 8.79 GiB/s | 0 B |
| 10 + 4 | 64 KB | 14.4 GiB/s | 27.7 GiB/s | 2.5 KB | 12.6 GiB/s | 2.4 KB |
| 10 + 4 | 1 MB | 9.54 GiB/s | 18.2 GiB/s | 2.6 KB | 7.77 GiB/s | 2.6 KB |
| 10 + 4 | 4 MB | 9.63 GiB/s | 20.2 GiB/s | 3.1 KB | 9.72 GiB/s | 10.4 KB |
| 10 + 4 | 16 MB | 8.18 GiB/s | 20.5 GiB/s | 3.1 KB | 10.4 GiB/s | 41.6 KB |
| 4 + 2 | 1 MB | 12.2 GiB/s | 37.3 GiB/s | 2.5 KB | 12.2 GiB/s | 2.5 KB |
| 17 + 3 | 1 MB | 13.4 GiB/s | 23.1 GiB/s | 2.6 KB | 14.7 GiB/s | 2.6 KB |
| 32 + 16 | 1 MB | 2.87 GiB/s | 8.41 GiB/s | 293 KB | 5.19 GiB/s | 10.5 KB |
| 64 + 4 | 4 MB | 10.9 GiB/s | 27.9 GiB/s | 3.1 KB | 23.5 GiB/s | 12.3 KB |
| 128 + 128 | 1 KB | 0.42 GiB/s | 1.32 GiB/s | 2.6 KB | 0.93 GiB/s | 2.6 KB |

### Rebuild lost shards, 6 cores

| Data + parity | Shard size | Lost shards | New arrays | Allocated | Own arrays | Allocated |
|---|---:|---|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 8.38 GiB/s | 4.3 KB | 9.22 GiB/s | 424 B |
| 10 + 4 | 64 KB | 1 data | 38.1 GiB/s | 66.7 KB | 54.9 GiB/s | 2.9 KB |
| 10 + 4 | 64 KB | 4 data | 15.9 GiB/s | 259 KB | 26.1 GiB/s | 2.9 KB |
| 10 + 4 | 64 KB | 1 parity | 38.6 GiB/s | 66.7 KB | 53.9 GiB/s | 2.9 KB |
| 10 + 4 | 64 KB | 1 data + 1 parity | 25.7 GiB/s | 131 KB | 39.5 GiB/s | 2.9 KB |
| 10 + 4 | 1 MB | 1 data | 15.3 GiB/s | 1.0 MB | 35.5 GiB/s | 3.0 KB |
| 10 + 4 | 1 MB | 4 data | 11.8 GiB/s | 4.0 MB | 17.2 GiB/s | 3.0 KB |
| 10 + 4 | 16 MB | 1 data | 30.9 GiB/s | 16.0 MB | 31.8 GiB/s | 3.5 KB |
| 10 + 4 | 16 MB | 4 data | 18.8 GiB/s | 64.0 MB | 20.6 GiB/s | 3.5 KB |
| 5 + 2 | 1 MB | 2 data | 3.54 GiB/s | 2.0 MB | 36.2 GiB/s | 2.9 KB |
| 17 + 3 | 1 MB | 3 data | 15.7 GiB/s | 3.0 MB | 23.0 GiB/s | 3.0 KB |
| 32 + 16 | 1 MB | 1 data | 27.9 GiB/s | 1.0 MB | 30.7 GiB/s | 3.6 KB |
| 32 + 16 | 1 MB | 16 data | 6.07 GiB/s | 16.3 MB | 8.40 GiB/s | 289 KB |

### Update one shard

On one core. The throughput counts only the changed shard.

| Data + parity | Shard size | `Update` | Allocated |
|---|---:|---:|---:|
| 10 + 4 | 1 KB | 6.51 GiB/s | 0 B |
| 10 + 4 | 64 KB | 9.07 GiB/s | 0 B |
| 10 + 4 | 1 MB | 2.50 GiB/s | 0 B |
| 10 + 4 | 16 MB | 1.86 GiB/s | 0 B |
| 17 + 3 | 1 MB | 4.10 GiB/s | 0 B |
| 32 + 16 | 1 MB | 0.61 GiB/s | 0 B |
| 64 + 4 | 1 MB | 2.50 GiB/s | 0 B |

### Streams, 6 cores

10 + 4 shards. `DecodeAsync` and `ReconstructAsync` replace two lost data shards.

| Method | File | Chunk size | Throughput | Allocated |
|---|---:|---:|---:|---:|
| `EncodeAsync` | 16 MB | 64 KB | 3.06 GiB/s | 65.8 KB |
| `EncodeAsync` | 64 MB | 256 KB | 2.13 GiB/s | 65.1 KB |
| `EncodeAsync` | 256 MB | 256 KB | 2.21 GiB/s | 256 KB |
| `DecodeAsync` | 16 MB | 64 KB | 4.01 GiB/s | 65.4 KB |
| `DecodeAsync` | 64 MB | 256 KB | 2.73 GiB/s | 69.7 KB |
| `DecodeAsync` | 256 MB | 256 KB | 2.77 GiB/s | 270 KB |
| `ReconstructAsync` | 16 MB | 64 KB | 7.38 GiB/s | 69.8 KB |
| `ReconstructAsync` | 64 MB | 256 KB | 3.90 GiB/s | 73.3 KB |
| `ReconstructAsync` | 256 MB | 256 KB | 4.09 GiB/s | 287 KB |
| `VerifyAsync` | 16 MB | 64 KB | 5.95 GiB/s | 65.2 KB |
| `VerifyAsync` | 64 MB | 256 KB | 2.89 GiB/s | 65.5 KB |
| `VerifyAsync` | 256 MB | 256 KB | 2.98 GiB/s | 259 KB |
