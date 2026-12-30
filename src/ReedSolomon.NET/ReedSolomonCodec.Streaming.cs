using ReedSolomon.NET.Internal.Shards;
using ReedSolomon.NET.Internal.Streaming;

namespace ReedSolomon.NET;

public sealed partial class ReedSolomonCodec
{
    /// <summary>
    /// Encodes a stream into one stream per shard, using constant memory.
    /// </summary>
    /// <remarks>
    /// The shards carry no metadata. To decode them you need the returned length,
    /// the shard counts, the chunk size, and the position of each shard. The data
    /// is distributed chunk by chunk, so restore it with <see cref="DecodeAsync"/>
    /// and not with <see cref="Join(byte[][], int)"/>.
    /// </remarks>
    /// <param name="source">Data to encode, read to its end.</param>
    /// <param name="shards">Receives the data shards, then the parity shards.</param>
    /// <param name="options">Chunk size and I/O concurrency, or null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Number of bytes read from the source.</returns>
    /// <exception cref="ArgumentException">There are not exactly <see cref="TotalShards"/> shard streams.</exception>
    public async Task<long> EncodeAsync(
        Stream source,
        IReadOnlyList<Stream> shards,
        ReedSolomonStreamOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ShardValidation.ThrowIfAnyStreamIsMissing(shards, TotalShards, nameof(shards));

        var pipeline = CreatePipeline(options, cancellationToken);
        var encoder = new StreamEncoder(source, shards, DataShards, _parity, pipeline);

        return await encoder
            .RunAsync()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Computes the parity of data that is already split into shards, using constant memory.
    /// </summary>
    /// <remarks>
    /// To verify the shards or to rebuild lost ones later, pass the data streams
    /// followed by the parity streams to <see cref="VerifyAsync"/> or
    /// <see cref="ReconstructAsync"/>. Do not use
    /// <see cref="DecodeAsync"/>, which expects data that was distributed chunk by
    /// chunk and can write wrong data here without an error.
    /// </remarks>
    /// <param name="data">The data shards, all of the same length.</param>
    /// <param name="parity">Receives the parity shards.</param>
    /// <param name="options">Chunk size and I/O concurrency, or null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="ArgumentException">
    /// There are not exactly <see cref="DataShards"/> data streams and <see cref="ParityShards"/> parity streams.
    /// </exception>
    /// <exception cref="InvalidDataException">The data shards differ in length.</exception>
    public async Task EncodeParityAsync(
        IReadOnlyList<Stream> data,
        IReadOnlyList<Stream> parity,
        ReedSolomonStreamOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ShardValidation.ThrowIfAnyStreamIsMissing(data, DataShards, nameof(data));
        ShardValidation.ThrowIfAnyStreamIsMissing(parity, ParityShards, nameof(parity));

        var pipeline = CreatePipeline(options, cancellationToken);
        var encoder = new StreamParityEncoder(data, parity, _parity, pipeline);

        await encoder
            .RunAsync()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Restores the original data from shard streams, using constant memory.
    /// </summary>
    /// <remarks>
    /// Reads parity only to replace lost data shards. Corruption is not detected,
    /// so check each shard first and pass null for a corrupt one. Shards from
    /// <see cref="Split"/> are laid out differently and need
    /// <see cref="Join(byte[][], int)"/>.
    /// </remarks>
    /// <param name="shards">All shards in order, with null for each lost one.</param>
    /// <param name="destination">Receives the original data.</param>
    /// <param name="length">Length of the original data, as returned by the encoder.</param>
    /// <param name="options">
    /// Chunk size and I/O concurrency, or null for the defaults. The chunk size
    /// must be the one used to encode: another one can write wrong data without
    /// an error.
    /// </param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="ArgumentException">
    /// There are not exactly <see cref="TotalShards"/> entries, or fewer than
    /// <see cref="DataShards"/> shards are present.
    /// </exception>
    /// <exception cref="EndOfStreamException">The shards are shorter than the length requires.</exception>
    /// <exception cref="InvalidDataException">The shards differ in length.</exception>
    public async Task DecodeAsync(
        IReadOnlyList<Stream?> shards,
        Stream destination,
        long length,
        ReedSolomonStreamOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        var pipeline = CreatePipeline(options, cancellationToken);
        var plan = _rebuilder.PlanRecovery(shards, isWanted: index => index < DataShards);
        var decoder = new StreamDecoder(shards, destination, length, DataShards, plan, _rebuilder, pipeline);

        await decoder
            .RunAsync()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Rebuilds lost shards from the remaining shard streams, using constant memory.
    /// </summary>
    /// <remarks>
    /// Corruption is not detected, and neither are shards that all lost the same
    /// number of bytes at the end. Check the shards first, for example by checksum.
    /// </remarks>
    /// <param name="shards">All shards in order, with null for each lost one.</param>
    /// <param name="rebuilt">
    /// Receives the rebuilt shards, in the same order. Null for each present shard, and
    /// for each lost one that you do not need.
    /// </param>
    /// <param name="options">Chunk size and I/O concurrency, or null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="ArgumentException">
    /// A list does not have exactly <see cref="TotalShards"/> entries, fewer than
    /// <see cref="DataShards"/> shards are present, or a present shard has a stream in
    /// <paramref name="rebuilt"/>.
    /// </exception>
    /// <exception cref="InvalidDataException">The shards differ in length.</exception>
    public async Task ReconstructAsync(
        IReadOnlyList<Stream?> shards,
        IReadOnlyList<Stream?> rebuilt,
        ReedSolomonStreamOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rebuilt);
        ShardValidation.ThrowIfWrongCount(rebuilt.Count, TotalShards, nameof(rebuilt));

        var pipeline = CreatePipeline(options, cancellationToken);
        var plan = _rebuilder.PlanRecovery(shards, isWanted: index => rebuilt[index] is not null);
        ShardValidation.ValidateRebuiltStreams(shards, rebuilt);
        var rebuilder = new StreamRebuilder(shards, rebuilt, plan, _rebuilder, pipeline);

        await rebuilder
            .RunAsync()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Checks that the parity shards match the data shards, using constant memory.
    /// </summary>
    /// <param name="shards">All shards in order. None may be null.</param>
    /// <param name="options">Chunk size and I/O concurrency, or null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// True when they match, false when any shard is corrupt. Empty shards match,
    /// because they are what encoding an empty source writes.
    /// </returns>
    /// <exception cref="ArgumentException">There are not exactly <see cref="TotalShards"/> shard streams.</exception>
    /// <exception cref="InvalidDataException">The shards differ in length.</exception>
    public async Task<bool> VerifyAsync(
        IReadOnlyList<Stream> shards,
        ReedSolomonStreamOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ShardValidation.ThrowIfAnyStreamIsMissing(shards, TotalShards, nameof(shards));

        var pipeline = CreatePipeline(options, cancellationToken);
        var verifier = new StreamVerifier(shards, ParityShards, _parity, pipeline);

        return await verifier
            .RunAsync()
            .ConfigureAwait(false);
    }

    private ShardStreamPipeline CreatePipeline(ReedSolomonStreamOptions? options, CancellationToken cancellationToken)
    {
        options ??= ReedSolomonStreamOptions.Default;
        options.Validate();

        return new ShardStreamPipeline(TotalShards, options, cancellationToken);
    }
}
