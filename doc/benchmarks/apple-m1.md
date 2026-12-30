# Apple M1

| | |
|---|---|
| Computer | Mac mini |
| CPU | Apple M1 |
| Cores | 8 cores: 4 performance and 4 efficiency, one thread each |
| Memory | 16 GB |
| Caches | performance cores: 128 KB L1d each and 12 MB L2; efficiency cores: 64 KB L1d each and 4 MB L2 |
| System | macOS, .NET 10 |
| Instructions the CPU has | NEON |
| ReedSolomon.NET | 2.0.0 |

See [benchmarks](../benchmarks.md) for how to read the results.

## NEON

### Encode and verify

`Encode` on one core allocates nothing.

| Data + parity | Shard size | `Encode`, 1 core | `Encode`, 8 cores | Allocated | `Verify`, 8 cores | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 9.22 GiB/s | 9.63 GiB/s | 0 B | 7.59 GiB/s | 0 B |
| 10 + 4 | 64 KB | 10.5 GiB/s | 16.4 GiB/s | 3.1 KB | 8.80 GiB/s | 3.1 KB |
| 10 + 4 | 1 MB | 9.78 GiB/s | 26.6 GiB/s | 3.1 KB | 16.8 GiB/s | 3.1 KB |
| 10 + 4 | 4 MB | 9.22 GiB/s | 22.5 GiB/s | 3.2 KB | 16.9 GiB/s | 12.5 KB |
| 10 + 4 | 16 MB | 9.55 GiB/s | 24.3 GiB/s | 3.3 KB | 17.6 GiB/s | 49.7 KB |
| 4 + 2 | 1 MB | 16.9 GiB/s | 41.1 GiB/s | 3.1 KB | 19.7 GiB/s | 2.7 KB |
| 17 + 3 | 1 MB | 12.3 GiB/s | 34.5 GiB/s | 3.1 KB | 24.7 GiB/s | 3.2 KB |
| 32 + 16 | 1 MB | 2.48 GiB/s | 9.43 GiB/s | 3.3 KB | 7.49 GiB/s | 13.1 KB |
| 64 + 4 | 4 MB | 9.46 GiB/s | 29.2 GiB/s | 3.3 KB | 27.6 GiB/s | 13.3 KB |
| 128 + 128 | 1 KB | 0.30 GiB/s | 0.89 GiB/s | 3.1 KB | 0.74 GiB/s | 3.1 KB |

### Rebuild lost shards, 8 cores

| Data + parity | Shard size | Lost shards | New arrays | Allocated | Own arrays | Allocated |
|---|---:|---|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 7.32 GiB/s | 4.3 KB | 8.12 GiB/s | 424 B |
| 10 + 4 | 64 KB | 1 data | 28.0 GiB/s | 67.3 KB | 31.1 GiB/s | 3.4 KB |
| 10 + 4 | 64 KB | 4 data | 13.1 GiB/s | 259 KB | 16.5 GiB/s | 3.5 KB |
| 10 + 4 | 64 KB | 1 parity | 28.3 GiB/s | 67.3 KB | 34.2 GiB/s | 3.4 KB |
| 10 + 4 | 64 KB | 1 data + 1 parity | 19.3 GiB/s | 131 KB | 24.1 GiB/s | 3.5 KB |
| 10 + 4 | 1 MB | 1 data | 45.8 GiB/s | 1.0 MB | 61.7 GiB/s | 3.3 KB |
| 10 + 4 | 1 MB | 4 data | 17.4 GiB/s | 4.0 MB | 26.2 GiB/s | 3.5 KB |
| 10 + 4 | 16 MB | 1 data | 35.3 GiB/s | 16.0 MB | 38.0 GiB/s | 3.7 KB |
| 10 + 4 | 16 MB | 4 data | 20.7 GiB/s | 64.0 MB | 24.4 GiB/s | 3.7 KB |
| 5 + 2 | 1 MB | 2 data | 23.8 GiB/s | 2.0 MB | 39.6 GiB/s | 3.3 KB |
| 17 + 3 | 1 MB | 3 data | 25.1 GiB/s | 3.0 MB | 33.7 GiB/s | 3.6 KB |
| 32 + 16 | 1 MB | 1 data | 34.6 GiB/s | 1.0 MB | 37.1 GiB/s | 3.7 KB |
| 32 + 16 | 1 MB | 16 data | 7.93 GiB/s | 16.0 MB | 9.37 GiB/s | 4.0 KB |

### Update one shard

On one core. The throughput counts only the changed shard.

| Data + parity | Shard size | `Update` | Allocated |
|---|---:|---:|---:|
| 10 + 4 | 1 KB | 5.31 GiB/s | 0 B |
| 10 + 4 | 64 KB | 7.13 GiB/s | 0 B |
| 10 + 4 | 1 MB | 6.17 GiB/s | 0 B |
| 10 + 4 | 16 MB | 4.43 GiB/s | 0 B |
| 17 + 3 | 1 MB | 7.89 GiB/s | 0 B |
| 32 + 16 | 1 MB | 1.66 GiB/s | 0 B |
| 64 + 4 | 1 MB | 6.30 GiB/s | 0 B |

### Streams, 8 cores

10 + 4 shards. `DecodeAsync` and `ReconstructAsync` replace two lost data shards.

| Method | File | Chunk size | Throughput | Allocated |
|---|---:|---:|---:|---:|
| `EncodeAsync` | 16 MB | 64 KB | 6.44 GiB/s | 66.4 KB |
| `EncodeAsync` | 64 MB | 256 KB | 7.70 GiB/s | 78.9 KB |
| `EncodeAsync` | 256 MB | 256 KB | 7.79 GiB/s | 310 KB |
| `DecodeAsync` | 16 MB | 64 KB | 8.29 GiB/s | 77.6 KB |
| `DecodeAsync` | 64 MB | 256 KB | 10.5 GiB/s | 78.0 KB |
| `DecodeAsync` | 256 MB | 256 KB | 10.8 GiB/s | 307 KB |
| `ReconstructAsync` | 16 MB | 64 KB | 10.1 GiB/s | 90.9 KB |
| `ReconstructAsync` | 64 MB | 256 KB | 14.0 GiB/s | 82.1 KB |
| `ReconstructAsync` | 256 MB | 256 KB | 14.3 GiB/s | 323 KB |
| `VerifyAsync` | 16 MB | 64 KB | 7.14 GiB/s | 74.2 KB |
| `VerifyAsync` | 64 MB | 256 KB | 8.80 GiB/s | 77.9 KB |
| `VerifyAsync` | 256 MB | 256 KB | 9.10 GiB/s | 303 KB |
