# Benchmarks

The [README](../README.md#performance) compares all machines. Each machine has a page with its
CPU, memory, system, all results, and the memory each call allocates.

| In the tables | Machine | Cores / threads | Memory | Instructions used |
|---|---|---:|---:|---|
| EPYC 9V45, GFNI | [Azure `Standard_D8als_v7`, AMD EPYC 9V45](benchmarks/azure-standard-d8als-v7.md) | 4 / 8 | 16 GB | GFNI with AVX-512 |
| EPYC 9V45, AVX2 | [Same machine, GFNI off](benchmarks/azure-standard-d8als-v7.md#avx2) | 4 / 8 | 16 GB | AVX2 |
| Apple M1 | [Mac mini](benchmarks/apple-m1.md) | 8 / 8 | 16 GB | NEON |
| Ryzen 5 4500U | [Windows laptop](benchmarks/amd-ryzen-5-4500u.md) | 6 / 6 | 16 GB | AVX2 |
| Cobalt 100 | [Azure `Standard_D4pls_v6`](benchmarks/azure-standard-d4pls-v6.md) | 4 / 4 | 8 GB | NEON |

## How to read the results

- Throughput counts the data, not the parity. 1 GiB/s is 1.07 GB/s. For rebuilding it counts
  all data shards, however many are lost, and for `Update` only the changed shard.
- Some libraries also count the parity. To compare encode speeds with theirs, multiply these
  by (K + M) / K, which is 1.4 for 10 + 4.
- The shards and streams are in memory. Disks and networks are usually slower than the codec.
- The matrix for rebuilding is already in the cache of the codec, as it is from the second
  rebuild of the same lost shards on.
- On several cores, large shards are limited by the speed of the memory.
- The codec uses the best instructions the CPU has. On a CPU with GFNI, `DOTNET_EnableGFNI=0`
  shows what the same machine does without it.

## Run them yourself

This runs exactly what the tables show, and takes about 25 minutes. In PowerShell, write it
on one line, without the backslashes:

```bash
dotnet run --project tests/ReedSolomon.NET.Benchmark -c Release -- --filter \
  '*.EncodeBenchmarks.*' \
  '*.SerialEncodeBenchmarks.*' \
  '*.ReconstructBenchmarks.Reconstruct(*CacheDecodeMatrices: True*' \
  '*.ReconstructBenchmarks.ReconstructInto(*CacheDecodeMatrices: True*' \
  '*.UpdateBenchmarks.IncrementalUpdate*' \
  '*.StreamingBenchmarks.Streaming*'
```

Add `--job short` for a quick look, or use `--filter "*"` for everything. Close other
programs first, and compare only results from the same machine and runtime.

[Azure VMs](azure-vms.md) has the commands to create the two VMs above.
