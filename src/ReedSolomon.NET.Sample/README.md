# Sample command-line tool

Splits a file into shards, so that you can lose some of them and still get the file back.

## Try it

```bash
cd src/ReedSolomon.NET.Sample

dotnet run -c Release -- encode -s video.mp4 -d shards     # split into 10 data + 4 parity shards
rm shards/shard.02 shards/shard.07                         # lose any 4 of them, or fewer
dotnet run -c Release -- verify -d shards                  # shows what is lost or corrupt
dotnet run -c Release -- decode -d shards -o copy.mp4      # restores the file
dotnet run -c Release -- repair -d shards                  # rebuilds the lost shards
```

## What is on the disk after `encode`

For a `video.mp4` of 100 MB, with 10 data and 4 parity shards:

```text
video.mp4          100 MB   your file, not changed
shards/
  shard.00          10 MB   data
  shard.01          10 MB   data
  ...
  shard.09          10 MB   data
  shard.10          10 MB   parity
  shard.11          10 MB   parity
  shard.12          10 MB   parity
  shard.13          10 MB   parity
```

The shards take 140 MB together. There is no other file: each shard also stores the shard
counts, the filename, and the SHA-256 of the original.

**Any 10 of the 14 shards restore the file**, no matter which ones. Copy them to different disks
or machines, because shards on one disk are all lost together with it. To decode, put at least 10
of them in one folder again, with the same names.

## Choose the number of shards

| Option | Name | Meaning | Default |
|---|---|---|---:|
| `-k` | K, data shards | The file is split into this many parts | 10 |
| `-m` | M, parity shards | This many shards can be lost | 4 |

```bash
dotnet run -c Release -- encode -s video.mp4 -d shards -k 4 -m 2
```

- **M is the safety.** With `-m 2`, any 2 shards can be lost. A third loss means the file is gone.
- **M / K is the price.** 4 + 2 needs 2 / 4 = 50% more disk space than the file.
- **K + M is the number of places** to store them, one disk or machine for each shard. It can be 256
  at most.

| K + M | Shards that can be lost | Disk space for a 100 MB file | Size of each shard |
|---|---:|---:|---:|
| 4 + 2 | 2 | 150 MB | 25 MB |
| 10 + 4 | 4 | 140 MB | 10 MB |
| 17 + 3 | 3 | 118 MB | 5.9 MB |
| Two extra copies of the file | 2 | 300 MB | 100 MB |

`decode`, `verify`, and `repair` read K and M from the shards. You do not have to remember them.

## Commands

| Command | What it does |
|---|---|
| `encode` | Writes the shards |
| `verify` | Checks each chunk against its SHA-256, and the parity against the data |
| `repair` | Rebuilds lost and corrupt shards in place |
| `decode` | Restores the file, even with lost or corrupt parts, and checks its SHA-256 |
| `inmemory` | Runs the in-memory methods on a small example |
| `streaming`, `demo`, `remote` | Encode a file, drop random shards, and restore it. The file is yours, random, or downloaded |

Add `--help` to a command for its options. A command exits with 0 when it worked. `verify` also exits
with 0 when shards are damaged but the file can still be restored, so read its output.

## What it protects against

- **Lost shards.** Up to M files can be missing.
- **Damaged shards.** Each chunk of up to 4 MB has its own SHA-256, so a bad byte costs one chunk, not
  the shard. The file can be restored as long as K chunks at each position are good, even when
  every shard has some damage. One header in the set has to be good.
- **Failed runs.** `encode`, `repair`, and `decode` write to temporary files first and put them in place
  when they are complete and on the disk. If `encode` is stopped by force while it replaces a
  set, the old shards are in a `.reedsolomon-*.tmp` folder next to the new ones.
- **Wrong results.** `decode` and `repair` compare the SHA-256 of the restored data with the original
  before they put a file in place.

It does not encrypt the shards, and the checksums do not stop a person who changes them on purpose.

## Inside a shard

The 100 MB video is cut into 30 pieces of 3.3 MB, called chunks. Encoding takes 10 of them at a time,
writes one to each data shard, and adds 4 parity chunks. Such a row is called a stripe.

Each shard file starts with a header, and each chunk is followed by its checksum of 32 bytes:

<img src="../../assets/sample-shards.svg" alt="The 14 shard files in columns. Each has a header, and three chunks with a checksum after each. Data chunks 1 to 30 fill the ten data shards row by row." width="100%" />

**Why chunks?** When a disk returns one wrong byte in chunk 11, its checksum no longer matches. Only
chunk 11 is lost, and chunks 1 and 21 of `shard.00` are still used. A chunk is 4 MB or smaller, and a
larger file has more of them.

**What is in the header?** Text that you can read with `head -c 400 shards/shard.00`:

| Field | Example | Meaning |
|---|---|---|
| `ShardIndex` | 0 | The number of this shard |
| `DataShards`, `ParityShards` | 10, 4 | K and M |
| `OriginalLength` | 100000000 | The size of the original file in bytes |
| `ChunkSize` | 3333334 | The size of a chunk in bytes |
| `Sha256` | `B4AD1DD1...` | The checksum of the original file, to check the restored one |
| `OriginalFileName` | `video.mp4` | The name for the restored file |
| `Version`, `Algorithm` | 1, `Reed-Solomon GF(2^8)` | The format of the shard files |

The header has a checksum too, in its last 32 bytes. All checksums are SHA-256.

## The code

| Folder | What it contains |
|---|---|
| [`Workflows/`](Workflows) | Encode, decode, verify, and repair a file |
| [`Storage/`](Storage) | Read and write the shard files |
| [`Demos/`](Demos) | The in-memory methods, and a test run that drops shards |
| [`Downloads/`](Downloads) | The download for `remote` |
| [`Commands/`](Commands) | The command line |

To protect files in your own program, copy `Workflows` and `Storage`. On Linux and macOS, also
copy the `System.IO.DisableFileLocking` setting from the project file. Without it, .NET cannot read
a file that another program has locked, such as a mounted disk image.
