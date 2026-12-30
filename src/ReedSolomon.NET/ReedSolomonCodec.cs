using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Multiplication;
using ReedSolomon.NET.Internal.Parity;
using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET;

/// <summary>
/// Computes the parity shards of data shards, and checks and updates them.
/// </summary>
/// <remarks>
/// <para>
/// In a shard array, data shards come first and parity shards follow, all of the
/// same length.
/// </para>
/// <para>
/// One instance can be used by many threads at once, as long as each operation
/// has its own buffers and streams. Creating one is not free, so share it.
/// </para>
/// </remarks>
public sealed class ReedSolomonCodec
{
    /// <summary>
    /// GF(2^8) has 256 elements, and every shard needs its own.
    /// </summary>
    private const int MaxTotalShards = 256;

    private readonly ParityCalculator _parity;

    /// <summary>
    /// Creates a codec for a fixed number of data and parity shards.
    /// </summary>
    /// <param name="dataShards">Shards that hold the data.</param>
    /// <param name="parityShards">Shards that can be lost without losing data.</param>
    /// <param name="options">Core and memory limits, or null for the defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A shard count is not positive, their sum exceeds 256, or an option is invalid.
    /// </exception>
    public ReedSolomonCodec(int dataShards, int parityShards, ReedSolomonOptions? options = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dataShards);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(parityShards);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dataShards, MaxTotalShards);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(parityShards, MaxTotalShards - dataShards);

        options ??= ReedSolomonOptions.Default;
        options.Validate();

        DataShards = dataShards;
        ParityShards = parityShards;

        var codingMatrix = Matrix.BuildCodingMatrix(dataShards, TotalShards);
        var parityRows = codingMatrix[dataShards..];
        var multiplier = new ShardMultiplier(dataShards, options.Workers);

        _parity = new ParityCalculator(parityRows, dataShards, multiplier);
    }

    /// <summary>
    /// Number of shards that hold the data.
    /// </summary>
    public int DataShards { get; }

    /// <summary>
    /// Number of shards that can be lost without losing data.
    /// </summary>
    public int ParityShards { get; }

    /// <summary>
    /// Number of data and parity shards together.
    /// </summary>
    public int TotalShards => DataShards + ParityShards;

    /// <summary>
    /// Computes the parity shards from the data shards, in place.
    /// </summary>
    /// <param name="shards">All shards, allocated. The parity shards are overwritten.</param>
    /// <exception cref="ArgumentException">
    /// The array does not hold <see cref="TotalShards"/> non-empty shards of equal
    /// length, or a parity shard is the same array as another shard.
    /// </exception>
    public void Encode(byte[][] shards)
    {
        var shardLength = ShardValidation.GetShardLength(shards, TotalShards);
        ShardValidation.ThrowIfParityIsShared(shards, DataShards);

        _parity.Compute(shards, shardLength);
    }

    /// <summary>
    /// Checks that the parity shards match the data shards.
    /// </summary>
    /// <param name="shards">All shards. They are not modified.</param>
    /// <returns>True when they match, false when any shard is corrupt.</returns>
    /// <exception cref="ArgumentException">
    /// The array does not hold <see cref="TotalShards"/> non-empty shards of equal length.
    /// </exception>
    public bool Verify(byte[][] shards)
    {
        var shardLength = ShardValidation.GetShardLength(shards, TotalShards);

        return _parity.Matches(shards, shardLength);
    }

    /// <summary>
    /// Replaces one data shard and adjusts the parity to match. Much cheaper than
    /// <see cref="Encode"/>, because the other data shards are not read.
    /// </summary>
    /// <param name="shards">All shards, with parity that matches the current data.</param>
    /// <param name="shardIndex">Which data shard to replace.</param>
    /// <param name="newData">New content. It must not overlap the shard being replaced or any parity shard.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is not that of a data shard.</exception>
    /// <exception cref="ArgumentException">
    /// The shards or the new data have the wrong length, buffers overlap, or
    /// another shard is the same array as the one being replaced.
    /// </exception>
    public void Update(byte[][] shards, int shardIndex, ReadOnlySpan<byte> newData)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(shardIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(shardIndex, DataShards);

        ShardValidation.GetShardLength(shards, TotalShards);
        ShardValidation.ThrowIfParityIsShared(shards, DataShards);
        ShardValidation.ValidateNewData(shards, DataShards, shardIndex, newData);

        _parity.Update(shards, shardIndex, newData);
    }
}
