# Azure Standard_D8als_v7

| | |
|---|---|
| CPU | AMD EPYC 9V45 (Zen 5) |
| Cores | 4 cores, 8 threads (8 vCPUs) |
| Memory | 16 GB |
| Caches | per core 48 KB L1d and 1 MB L2; 32 MB L3 |
| System | Ubuntu 26.04.1 LTS, .NET 10.0.16 |
| Instructions the CPU has | SSSE3, AVX2, AVX-512 (F, BW, VL), GFNI |
| ReedSolomon.NET | 2.0.0 |

See [benchmarks](../benchmarks.md) for how to read the results.

## GFNI with AVX-512

What the codec uses on this CPU. The value for 17 + 3 with new arrays is from a second run,
because it varied too much in the first.

### Encode and verify

`Encode` on one core allocates nothing.

| Data + parity | Shard size | `Encode`, 1 core | `Encode`, 4 cores | Allocated | `Verify`, 4 cores | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 54.9 GiB/s | 55.4 GiB/s | 0 B | 25.4 GiB/s | 0 B |
| 10 + 4 | 64 KB | 60.6 GiB/s | 95.1 GiB/s | 2.9 KB | 41.4 GiB/s | 2.9 KB |
| 10 + 4 | 1 MB | 52.9 GiB/s | 157 GiB/s | 2.9 KB | 40.7 GiB/s | 2.9 KB |
| 10 + 4 | 4 MB | 33.0 GiB/s | 53.5 GiB/s | 3.5 KB | 24.5 GiB/s | 9.8 KB |
| 10 + 4 | 16 MB | 19.0 GiB/s | 36.1 GiB/s | 3.6 KB | 23.1 GiB/s | 41.9 KB |
| 4 + 2 | 1 MB | 57.4 GiB/s | 174 GiB/s | 2.9 KB | 37.6 GiB/s | 2.7 KB |
| 17 + 3 | 1 MB | 54.2 GiB/s | 168 GiB/s | 2.9 KB | 51.9 GiB/s | 2.6 KB |
| 32 + 16 | 1 MB | 11.9 GiB/s | 24.9 GiB/s | 256 KB | 13.3 GiB/s | 11.2 KB |
| 64 + 4 | 4 MB | 20.6 GiB/s | 41.3 GiB/s | 3.7 KB | 35.6 GiB/s | 14.5 KB |
| 128 + 128 | 1 KB | 1.82 GiB/s | 5.27 GiB/s | 2.9 KB | 3.19 GiB/s | 2.9 KB |

### Rebuild lost shards, 4 cores

| Data + parity | Shard size | Lost shards | New arrays | Allocated | Own arrays | Allocated |
|---|---:|---|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 25.4 GiB/s | 4.3 KB | 29.4 GiB/s | 424 B |
| 10 + 4 | 64 KB | 1 data | 66.1 GiB/s | 64.2 KB | 70.3 GiB/s | 400 B |
| 10 + 4 | 64 KB | 4 data | 62.6 GiB/s | 259 KB | 90.3 GiB/s | 3.3 KB |
| 10 + 4 | 64 KB | 1 parity | 63.5 GiB/s | 64.2 KB | 70.7 GiB/s | 400 B |
| 10 + 4 | 64 KB | 1 data + 1 parity | 81.8 GiB/s | 131 KB | 98.9 GiB/s | 3.3 KB |
| 10 + 4 | 1 MB | 1 data | 65.9 GiB/s | 1.0 MB | 213 GiB/s | 3.3 KB |
| 10 + 4 | 1 MB | 4 data | 36.4 GiB/s | 4.0 MB | 154 GiB/s | 3.3 KB |
| 10 + 4 | 16 MB | 1 data | 42.3 GiB/s | 16.0 MB | 43.9 GiB/s | 4.0 KB |
| 10 + 4 | 16 MB | 4 data | 33.2 GiB/s | 64.0 MB | 36.4 GiB/s | 4.0 KB |
| 5 + 2 | 1 MB | 2 data | 14.3 GiB/s | 2.0 MB | 183 GiB/s | 3.3 KB |
| 17 + 3 | 1 MB | 3 data | 39.4 GiB/s | 3.0 MB | 168 GiB/s | 3.4 KB |
| 32 + 16 | 1 MB | 1 data | 90.6 GiB/s | 1.0 MB | 111 GiB/s | 3.9 KB |
| 32 + 16 | 1 MB | 16 data | 12.0 GiB/s | 16.3 MB | 24.9 GiB/s | 238 KB |

### Update one shard

On one core. The throughput counts only the changed shard.

| Data + parity | Shard size | `Update` | Allocated |
|---|---:|---:|---:|
| 10 + 4 | 1 KB | 11.9 GiB/s | 0 B |
| 10 + 4 | 64 KB | 14.8 GiB/s | 0 B |
| 10 + 4 | 1 MB | 12.0 GiB/s | 0 B |
| 10 + 4 | 16 MB | 5.23 GiB/s | 0 B |
| 17 + 3 | 1 MB | 13.8 GiB/s | 0 B |
| 32 + 16 | 1 MB | 3.17 GiB/s | 0 B |
| 64 + 4 | 1 MB | 10.6 GiB/s | 0 B |

### Streams, 4 cores

10 + 4 shards. `DecodeAsync` and `ReconstructAsync` replace two lost data shards.

| Method | File | Chunk size | Throughput | Allocated |
|---|---:|---:|---:|---:|
| `EncodeAsync` | 16 MB | 64 KB | 9.77 GiB/s | 66.5 KB |
| `EncodeAsync` | 64 MB | 256 KB | 10.1 GiB/s | 68.3 KB |
| `EncodeAsync` | 256 MB | 256 KB | 9.64 GiB/s | 270 KB |
| `DecodeAsync` | 16 MB | 64 KB | 12.8 GiB/s | 70.3 KB |
| `DecodeAsync` | 64 MB | 256 KB | 12.1 GiB/s | 70.6 KB |
| `DecodeAsync` | 256 MB | 256 KB | 11.3 GiB/s | 279 KB |
| `ReconstructAsync` | 16 MB | 64 KB | 19.4 GiB/s | 76.8 KB |
| `ReconstructAsync` | 64 MB | 256 KB | 18.8 GiB/s | 75.1 KB |
| `ReconstructAsync` | 256 MB | 256 KB | 16.9 GiB/s | 303 KB |
| `VerifyAsync` | 16 MB | 64 KB | 13.4 GiB/s | 68.7 KB |
| `VerifyAsync` | 64 MB | 256 KB | 14.3 GiB/s | 68.7 KB |
| `VerifyAsync` | 256 MB | 256 KB | 13.7 GiB/s | 279 KB |

## AVX2

With `DOTNET_EnableGFNI=0`, as on CPUs without GFNI.

### Encode and verify

`Encode` on one core allocates nothing.

| Data + parity | Shard size | `Encode`, 1 core | `Encode`, 4 cores | Allocated | `Verify`, 4 cores | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 23.6 GiB/s | 23.6 GiB/s | 0 B | 15.3 GiB/s | 0 B |
| 10 + 4 | 64 KB | 28.1 GiB/s | 58.6 GiB/s | 2.9 KB | 35.2 GiB/s | 2.9 KB |
| 10 + 4 | 1 MB | 26.9 GiB/s | 95.5 GiB/s | 2.9 KB | 28.5 GiB/s | 2.7 KB |
| 10 + 4 | 4 MB | 13.6 GiB/s | 44.3 GiB/s | 3.5 KB | 21.2 GiB/s | 10.6 KB |
| 10 + 4 | 16 MB | 10.1 GiB/s | 33.8 GiB/s | 3.6 KB | 19.4 GiB/s | 41.2 KB |
| 4 + 2 | 1 MB | 44.5 GiB/s | 142 GiB/s | 2.9 KB | 36.1 GiB/s | 2.7 KB |
| 17 + 3 | 1 MB | 30.6 GiB/s | 117 GiB/s | 2.9 KB | 41.7 GiB/s | 2.6 KB |
| 32 + 16 | 1 MB | 5.20 GiB/s | 16.5 GiB/s | 272 KB | 10.6 GiB/s | 11.3 KB |
| 64 + 4 | 4 MB | 12.1 GiB/s | 40.9 GiB/s | 3.7 KB | 33.9 GiB/s | 14.6 KB |
| 128 + 128 | 1 KB | 0.77 GiB/s | 2.56 GiB/s | 2.9 KB | 1.96 GiB/s | 2.9 KB |

### Rebuild lost shards, 4 cores

| Data + parity | Shard size | Lost shards | New arrays | Allocated | Own arrays | Allocated |
|---|---:|---|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 15.4 GiB/s | 4.3 KB | 17.4 GiB/s | 424 B |
| 10 + 4 | 64 KB | 1 data | 94.3 GiB/s | 67.1 KB | 108 GiB/s | 3.3 KB |
| 10 + 4 | 64 KB | 4 data | 46.9 GiB/s | 259 KB | 58.7 GiB/s | 3.3 KB |
| 10 + 4 | 64 KB | 1 parity | 96.9 GiB/s | 67.1 KB | 110 GiB/s | 3.3 KB |
| 10 + 4 | 64 KB | 1 data + 1 parity | 71.0 GiB/s | 131 KB | 81.8 GiB/s | 3.3 KB |
| 10 + 4 | 1 MB | 1 data | 66.5 GiB/s | 1.0 MB | 220 GiB/s | 3.3 KB |
| 10 + 4 | 1 MB | 4 data | 31.9 GiB/s | 4.0 MB | 94.9 GiB/s | 3.3 KB |
| 10 + 4 | 16 MB | 1 data | 43.5 GiB/s | 16.0 MB | 45.4 GiB/s | 4.0 KB |
| 10 + 4 | 16 MB | 4 data | 30.9 GiB/s | 64.0 MB | 34.1 GiB/s | 4.1 KB |
| 5 + 2 | 1 MB | 2 data | 14.6 GiB/s | 2.0 MB | 136 GiB/s | 3.3 KB |
| 17 + 3 | 1 MB | 3 data | 41.3 GiB/s | 3.0 MB | 112 GiB/s | 3.4 KB |
| 32 + 16 | 1 MB | 1 data | 74.6 GiB/s | 1.0 MB | 113 GiB/s | 4.1 KB |
| 32 + 16 | 1 MB | 16 data | 9.96 GiB/s | 16.3 MB | 16.5 GiB/s | 289 KB |

### Update one shard

On one core. The throughput counts only the changed shard.

| Data + parity | Shard size | `Update` | Allocated |
|---|---:|---:|---:|
| 10 + 4 | 1 KB | 11.8 GiB/s | 0 B |
| 10 + 4 | 64 KB | 15.4 GiB/s | 0 B |
| 10 + 4 | 1 MB | 11.6 GiB/s | 0 B |
| 10 + 4 | 16 MB | 5.18 GiB/s | 0 B |
| 17 + 3 | 1 MB | 14.0 GiB/s | 0 B |
| 32 + 16 | 1 MB | 3.13 GiB/s | 0 B |
| 64 + 4 | 1 MB | 10.7 GiB/s | 0 B |

### Streams, 4 cores

10 + 4 shards. `DecodeAsync` and `ReconstructAsync` replace two lost data shards.

| Method | File | Chunk size | Throughput | Allocated |
|---|---:|---:|---:|---:|
| `EncodeAsync` | 16 MB | 64 KB | 8.26 GiB/s | 71.2 KB |
| `EncodeAsync` | 64 MB | 256 KB | 9.36 GiB/s | 71.8 KB |
| `EncodeAsync` | 256 MB | 256 KB | 8.61 GiB/s | 283 KB |
| `DecodeAsync` | 16 MB | 64 KB | 12.0 GiB/s | 74.4 KB |
| `DecodeAsync` | 64 MB | 256 KB | 11.5 GiB/s | 73.7 KB |
| `DecodeAsync` | 256 MB | 256 KB | 10.9 GiB/s | 291 KB |
| `ReconstructAsync` | 16 MB | 64 KB | 18.1 GiB/s | 79.9 KB |
| `ReconstructAsync` | 64 MB | 256 KB | 17.2 GiB/s | 77.9 KB |
| `ReconstructAsync` | 256 MB | 256 KB | 15.8 GiB/s | 304 KB |
| `VerifyAsync` | 16 MB | 64 KB | 12.3 GiB/s | 75.7 KB |
| `VerifyAsync` | 64 MB | 256 KB | 11.8 GiB/s | 72.4 KB |
| `VerifyAsync` | 256 MB | 256 KB | 11.3 GiB/s | 294 KB |

## GFNI alone

With `DOTNET_EnableAVX512=0`, as on CPUs with GFNI and no AVX-512. `Encode` on one core
allocates nothing.

| Data + parity | Shard size | `Encode`, 1 core | `Encode`, 4 cores | Allocated | `Verify`, 4 cores | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 33.5 GiB/s | 33.9 GiB/s | 0 B | 18.1 GiB/s | 0 B |
| 10 + 4 | 64 KB | 39.6 GiB/s | 72.6 GiB/s | 2.9 KB | 38.6 GiB/s | 2.9 KB |
| 10 + 4 | 1 MB | 34.2 GiB/s | 110 GiB/s | 2.9 KB | 31.2 GiB/s | 2.7 KB |
| 10 + 4 | 4 MB | 32.8 GiB/s | 48.5 GiB/s | 3.5 KB | 24.1 GiB/s | 9.7 KB |
| 10 + 4 | 16 MB | 23.3 GiB/s | 36.6 GiB/s | 3.6 KB | 21.2 GiB/s | 40.2 KB |
| 4 + 2 | 1 MB | 43.1 GiB/s | 125 GiB/s | 2.9 KB | 33.2 GiB/s | 2.7 KB |
| 17 + 3 | 1 MB | 39.5 GiB/s | 121 GiB/s | 2.9 KB | 34.0 GiB/s | 2.4 KB |
| 32 + 16 | 1 MB | 9.30 GiB/s | 20.0 GiB/s | 257 KB | 9.46 GiB/s | 11.1 KB |
| 64 + 4 | 4 MB | 26.0 GiB/s | 40.8 GiB/s | 3.6 KB | 35.7 GiB/s | 14.7 KB |
| 128 + 128 | 1 KB | 1.04 GiB/s | 3.36 GiB/s | 2.9 KB | 2.30 GiB/s | 2.9 KB |

## Create the same machine

See [Azure VMs](../azure-vms.md). Azure can give another CPU model for the same size, so
compare the output of `lscpu` with the table above.
