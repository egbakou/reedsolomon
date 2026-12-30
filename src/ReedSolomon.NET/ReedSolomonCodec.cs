using ReedSolomon.NET.Internal.Arithmetic;
using ReedSolomon.NET.Internal.Multiplication;
using ReedSolomon.NET.Internal.Parity;
using ReedSolomon.NET.Internal.Recovery;
using ReedSolomon.NET.Internal.Shards;

namespace ReedSolomon.NET;

/// <summary>
/// Encodes data into data and parity shards, and rebuilds lost shards from the
/// ones that remain.
/// </summary>
/// <remarks>
/// <para>
/// Any combination of lost shards can be rebuilt as long as at least
/// <see cref="DataShards"/> of them remain. The codec cannot tell which shard is
/// corrupt, so store a checksum per shard and treat a mismatch as a lost shard.
/// </para>
/// <para>
/// In a shard array, data shards come first and parity shards follow, all of the
/// same length.
/// </para>
/// <para>
/// One instance can be used by many threads at once, as long as each operation
/// has its own buffers and streams. Creating one is not free, so share it.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var codec = new ReedSolomonCodec(dataShards: 10, parityShards: 4);
/// byte[][] shards = codec.Split(data);
/// codec.Encode(shards);
///
/// shards[2] = []; // lost
/// codec.Reconstruct(shards);
/// byte[] restored = codec.Join(shards, data.Length);
/// </code>
/// </example>
public sealed partial class ReedSolomonCodec
{
    /// <summary>
    /// GF(2^8) has 256 elements, and every shard needs its own.
    /// </summary>
    private const int MaxTotalShards = 256;

    private readonly ParityCalculator _parity;
    private readonly ShardRebuilder _rebuilder;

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
        var planner = new RecoveryPlanner(codingMatrix, dataShards, options.MaxCachedDecodeMatrices);

        _parity = new ParityCalculator(parityRows, dataShards, multiplier);
        _rebuilder = new ShardRebuilder(planner, multiplier, TotalShards);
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

    internal int CachedPlanCount => _rebuilder.CachedPlanCount;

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
    /// Rebuilds every lost shard, data and parity.
    /// </summary>
    /// <param name="shards">
    /// All shards, with null or an empty array for each lost one. Those entries
    /// are replaced by new arrays.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Fewer than <see cref="DataShards"/> shards are present, or their lengths differ.
    /// </exception>
    public void Reconstruct(byte[][] shards)
        => _rebuilder.RebuildInPlace(shards, endIndex: TotalShards);

    /// <summary>
    /// Rebuilds the lost shards you choose, into arrays you provide.
    /// </summary>
    /// <remarks>
    /// Use it to rebuild many shard sets with the same arrays, or when only some of
    /// the lost shards are needed.
    /// </remarks>
    /// <param name="shards">All shards, with null or an empty array for each lost one. They are not modified.</param>
    /// <param name="rebuilt">
    /// One entry per shard, in the same order: the array that receives it, or null or
    /// an empty array when the shard is present or not needed. An array can be longer
    /// than the shards, for example a pooled one: only its first bytes are written.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Fewer than <see cref="DataShards"/> shards are present, or their lengths
    /// differ. Or an array in <paramref name="rebuilt"/> is for a shard that is
    /// present, is shorter than the shards, or is also used for another shard.
    /// </exception>
    public void Reconstruct(byte[][] shards, byte[][] rebuilt)
        => _rebuilder.RebuildInto(shards, rebuilt);

    /// <summary>
    /// Rebuilds the lost data shards and leaves lost parity shards alone. Faster
    /// than <see cref="Reconstruct(byte[][])"/> when only the data is needed.
    /// </summary>
    /// <param name="shards">
    /// All shards, with null or an empty array for each lost one. The entries of
    /// lost data shards are replaced by new arrays.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Fewer than <see cref="DataShards"/> shards are present, or their lengths differ.
    /// </exception>
    public void ReconstructData(byte[][] shards)
        => _rebuilder.RebuildInPlace(shards, endIndex: DataShards);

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

    /// <summary>
    /// Splits data into shards ready for <see cref="Encode"/>. The last data
    /// shards are padded with zeros, so keep the original length for
    /// <see cref="Join(byte[][], int)"/>.
    /// </summary>
    /// <remarks>
    /// Each data shard holds one contiguous part of the data. That is not how
    /// <see cref="EncodeAsync"/> distributes it, so restore these shards with Join and
    /// not with <see cref="DecodeAsync"/>.
    /// </remarks>
    /// <param name="data">Data to split. Must not be empty.</param>
    /// <returns><see cref="TotalShards"/> new arrays. The parity shards are zero.</returns>
    /// <exception cref="ArgumentException">The data is empty.</exception>
    public byte[][] Split(ReadOnlySpan<byte> data)
        => ShardLayout.Split(data, DataShards, ParityShards);

    /// <summary>
    /// Joins the data shards back into the original data.
    /// </summary>
    /// <remarks>
    /// For shards from <see cref="Split"/>. Shards that were encoded from a single
    /// stream are laid out differently and need <see cref="DecodeAsync"/>.
    /// </remarks>
    /// <param name="shards">The data shards. Parity shards may follow and are ignored.</param>
    /// <param name="length">Length of the original data.</param>
    /// <returns>A new array with the original data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    /// <exception cref="ArgumentException">
    /// A data shard that is needed is missing, or its length differs from the others.
    /// </exception>
    /// <exception cref="InvalidDataException">The data shards hold fewer bytes than the length.</exception>
    public byte[] Join(byte[][] shards, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        var data = new byte[length];
        Join(shards, data);

        return data;
    }

    /// <summary>
    /// Joins the data shards back into the original data, in a buffer you provide.
    /// </summary>
    /// <remarks>
    /// For shards from <see cref="Split"/>. Shards that were encoded from a single
    /// stream are laid out differently and need <see cref="DecodeAsync"/>.
    /// </remarks>
    /// <param name="shards">The data shards. Parity shards may follow and are ignored.</param>
    /// <param name="destination">Receives the data. Its length must be that of the original data.</param>
    /// <exception cref="ArgumentException">
    /// A data shard that is needed is missing, or its length differs from the others.
    /// </exception>
    /// <exception cref="InvalidDataException">The data shards hold fewer bytes than the destination.</exception>
    public void Join(byte[][] shards, Span<byte> destination)
        => ShardLayout.Join(shards, DataShards, destination);
}
