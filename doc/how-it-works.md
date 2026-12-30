# How it works

## The math

Encoding multiplies a matrix by the data. The first K rows are the identity, so the data
shards stay as they are. The M rows below compute the parity. With 2 + 2 shards and the
data `"OK"` (79 and 75):

```
| 1 0 |            | 79 |   data
| 0 1 |   | 79 |   | 75 |   data
| 3 2 | x | 75 | = | 71 |   parity
| 2 3 |            | 67 |   parity
```

Any K rows of this matrix can be inverted. To rebuild lost data, take the rows of K
shards you still have, invert them, and multiply by those shards. If both data shards
are lost, the two parity shards are enough:

```
| 3 2 |   | 71 |   | 79 |
| 2 3 | x | 67 | = | 75 |
```

The numbers fit in a byte because the arithmetic is not the usual one. In the field
GF(2^8), addition is XOR, and multiplication is a polynomial product reduced by
x^8 + x^4 + x^3 + x^2 + 1. Every number except zero has an inverse, which is what makes
the matrix inversion exact.

Backblaze has a good [introduction](https://www.backblaze.com/blog/reed-solomon/) with
pictures.

## The code

Encoding, verifying, and rebuilding are the same operation: some matrix rows times some
shards. Two loops do that work, and everything else prepares their arguments.

```
ReedSolomonCodec          public API and argument checks
  +- RecoveryPlanner      which shards to read, and which rows rebuild the lost ones
  +- ShardStreamPipeline  reads the next chunk while the current one is processed
  +- ShardMultiplier      splits the work into 16 KB tiles and between cores
       +- GfniKernel      on CPUs with GFNI: up to 20 inputs into one to four outputs
       +- TableKernel     elsewhere: two inputs into one to four outputs
```

To multiply a whole vector at once, `TableKernel` splits each byte into two halves of 4
bits and looks both up in a table of 16 products, with one shuffle instruction each.
`GfniKernel` multiplies with one instruction and needs no tables, so it has the registers
to read many inputs before it writes an output. Each loop is written once, and the JIT
compiles it for each vector size.

## What must not change

The polynomial in `Galois` and the construction in `Matrix.BuildCodingMatrix` decide the
parity bytes of shards that people have already stored. Tests compare them with the
output of klauspost/reedsolomon.
