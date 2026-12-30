# Azure Standard_D4pls_v6

| | |
|---|---|
| CPU | Azure Cobalt 100 (Arm Neoverse N2) |
| Cores | 4 cores, 4 threads (4 vCPUs) |
| Memory | 8 GB |
| Caches | per core 64 KB L1d and 1 MB L2; 128 MB L3 |
| System | Ubuntu 26.04.1 LTS, .NET 10.0.16 |
| Instructions the CPU has | NEON, SVE, SVE2 (16-byte vectors, the same size as NEON) |
| ReedSolomon.NET | 2.0.0 |

See [benchmarks](../benchmarks.md) for how to read the results.

## NEON

### Encode and verify

`Encode` on one core allocates nothing.

| Data + parity | Shard size | `Encode`, 1 core | `Encode`, 4 cores | Allocated | `Verify`, 4 cores | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4.70 GiB/s | 4.66 GiB/s | 0 B | 3.67 GiB/s | 0 B |
| 10 + 4 | 64 KB | 5.03 GiB/s | 15.4 GiB/s | 2.3 KB | 8.78 GiB/s | 2.2 KB |
| 10 + 4 | 1 MB | 4.94 GiB/s | 17.9 GiB/s | 2.3 KB | 9.34 GiB/s | 2.3 KB |
| 10 + 4 | 4 MB | 4.95 GiB/s | 16.1 GiB/s | 2.3 KB | 9.59 GiB/s | 9.1 KB |
| 10 + 4 | 16 MB | 4.59 GiB/s | 16.0 GiB/s | 2.3 KB | 9.04 GiB/s | 36.6 KB |
| 4 + 2 | 1 MB | 9.20 GiB/s | 31.3 GiB/s | 2.3 KB | 11.4 GiB/s | 2.3 KB |
| 17 + 3 | 1 MB | 6.21 GiB/s | 22.1 GiB/s | 2.3 KB | 13.6 GiB/s | 2.3 KB |
| 32 + 16 | 1 MB | 1.23 GiB/s | 4.21 GiB/s | 2.3 KB | 3.16 GiB/s | 9.3 KB |
| 64 + 4 | 4 MB | 4.69 GiB/s | 17.0 GiB/s | 2.4 KB | 13.1 GiB/s | 9.4 KB |
| 128 + 128 | 1 KB | 0.15 GiB/s | 0.55 GiB/s | 2.3 KB | 0.28 GiB/s | 2.2 KB |

### Rebuild lost shards, 4 cores

| Data + parity | Shard size | Lost shards | New arrays | Allocated | Own arrays | Allocated |
|---|---:|---|---:|---:|---:|---:|
| 10 + 4 | 1 KB | 4 data | 3.81 GiB/s | 4.3 KB | 4.13 GiB/s | 424 B |
| 10 + 4 | 64 KB | 1 data | 33.3 GiB/s | 66.6 KB | 35.2 GiB/s | 2.7 KB |
| 10 + 4 | 64 KB | 4 data | 14.3 GiB/s | 259 KB | 14.4 GiB/s | 2.7 KB |
| 10 + 4 | 64 KB | 1 parity | 32.5 GiB/s | 66.6 KB | 35.9 GiB/s | 2.7 KB |
| 10 + 4 | 64 KB | 1 data + 1 parity | 23.0 GiB/s | 131 KB | 26.1 GiB/s | 2.7 KB |
| 10 + 4 | 1 MB | 1 data | 27.9 GiB/s | 1.0 MB | 49.7 GiB/s | 2.7 KB |
| 10 + 4 | 1 MB | 4 data | 9.44 GiB/s | 4.0 MB | 17.8 GiB/s | 2.7 KB |
| 10 + 4 | 16 MB | 1 data | 31.5 GiB/s | 16.0 MB | 35.3 GiB/s | 2.8 KB |
| 10 + 4 | 16 MB | 4 data | 14.5 GiB/s | 64.0 MB | 16.0 GiB/s | 2.7 KB |
| 5 + 2 | 1 MB | 2 data | 11.1 GiB/s | 2.0 MB | 30.5 GiB/s | 2.6 KB |
| 17 + 3 | 1 MB | 3 data | 12.3 GiB/s | 3.0 MB | 22.2 GiB/s | 2.7 KB |
| 32 + 16 | 1 MB | 1 data | 36.9 GiB/s | 1.0 MB | 51.4 GiB/s | 2.8 KB |
| 32 + 16 | 1 MB | 16 data | 3.47 GiB/s | 16.0 MB | 4.16 GiB/s | 3.0 KB |

### Update one shard

On one core. The throughput counts only the changed shard.

| Data + parity | Shard size | `Update` | Allocated |
|---|---:|---:|---:|
| 10 + 4 | 1 KB | 3.01 GiB/s | 0 B |
| 10 + 4 | 64 KB | 3.72 GiB/s | 0 B |
| 10 + 4 | 1 MB | 3.20 GiB/s | 0 B |
| 10 + 4 | 16 MB | 2.57 GiB/s | 0 B |
| 17 + 3 | 1 MB | 4.55 GiB/s | 0 B |
| 32 + 16 | 1 MB | 0.91 GiB/s | 0 B |
| 64 + 4 | 1 MB | 2.92 GiB/s | 0 B |

### Streams, 4 cores

10 + 4 shards. `DecodeAsync` and `ReconstructAsync` replace two lost data shards.

| Method | File | Chunk size | Throughput | Allocated |
|---|---:|---:|---:|---:|
| `EncodeAsync` | 16 MB | 64 KB | 4.25 GiB/s | 60.0 KB |
| `EncodeAsync` | 64 MB | 256 KB | 4.37 GiB/s | 65.2 KB |
| `EncodeAsync` | 256 MB | 256 KB | 4.43 GiB/s | 257 KB |
| `DecodeAsync` | 16 MB | 64 KB | 5.43 GiB/s | 66.6 KB |
| `DecodeAsync` | 64 MB | 256 KB | 5.57 GiB/s | 69.6 KB |
| `DecodeAsync` | 256 MB | 256 KB | 5.34 GiB/s | 274 KB |
| `ReconstructAsync` | 16 MB | 64 KB | 7.63 GiB/s | 68.4 KB |
| `ReconstructAsync` | 64 MB | 256 KB | 7.68 GiB/s | 73.0 KB |
| `ReconstructAsync` | 256 MB | 256 KB | 7.04 GiB/s | 290 KB |
| `VerifyAsync` | 16 MB | 64 KB | 4.81 GiB/s | 59.8 KB |
| `VerifyAsync` | 64 MB | 256 KB | 5.03 GiB/s | 65.2 KB |
| `VerifyAsync` | 256 MB | 256 KB | 4.76 GiB/s | 255 KB |

## Create the same machine

See [Azure VMs](../azure-vms.md). Azure can give another CPU model for the same size, so
compare the output of `lscpu` with the table above.
