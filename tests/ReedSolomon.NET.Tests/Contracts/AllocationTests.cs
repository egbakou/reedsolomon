namespace ReedSolomon.NET.Tests.Contracts;

/// <summary>
/// Limits what the public operations may allocate.
/// </summary>
[Collection(nameof(AllocationTestCollection))]
public class AllocationTests
{
    [Fact]
    public void Update_LargeShard_AllocatesNothingAtSteadyState()
    {
        const int ShardSize = 64 * 1024;
        var codec = new ReedSolomonCodec(10, 4);
        var shards = MakeEncodedShards(codec, ShardSize, seed: 47);
        var newData = RandomBytes(ShardSize, seed: 48);

        // The first calls compile the code and fill the array pool.
        codec.Update(shards, shardIndex: 0, newData);
        codec.Update(shards, shardIndex: 0, RandomBytes(ShardSize, seed: 49));

        var before = GC.GetAllocatedBytesForCurrentThread();
        codec.Update(shards, shardIndex: 0, newData);
        var after = GC.GetAllocatedBytesForCurrentThread();

        (after - before).ShouldBe(0L, "Update must not allocate on the steady-state hot path.");
    }

    [Fact]
    public void MaxDegreeOfParallelism_One_EncodesOnTheCallingThread()
    {
        // Parallel dispatch allocates and the serial path does not, so an
        // encode this large shows which one ran.
        var codec = new ReedSolomonCodec(
            dataShards: 10,
            parityShards: 4,
            new ReedSolomonOptions { MaxDegreeOfParallelism = 1 });

        var shards = MakeShards(dataShards: 10, parityShards: 4, shardSize: 64 * 1024, seed: 2);
        codec.Encode(shards);

        var before = GC.GetAllocatedBytesForCurrentThread();
        codec.Encode(shards);
        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBe(0);
    }

    [Fact]
    public void Encode_SerialPath_AllocatesNothing()
    {
        const int DataShards = 2;
        const int ParityShards = 1;
        const int ShardSize = 4096;
        const int WarmupCalls = 200;
        const int MeasuredCalls = 100;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var shards = MakeShards(DataShards, ParityShards, ShardSize, seed: 200);

        for (var i = 0; i < WarmupCalls; i++)
        {
            codec.Encode(shards);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < MeasuredCalls; i++)
        {
            codec.Encode(shards);
        }

        var totalAllocated = GC.GetAllocatedBytesForCurrentThread() - before;

        totalAllocated.ShouldBe(0L, $"allocated bytes in {MeasuredCalls} calls");
    }

    [Fact]
    public void Verify_SerialPath_AllocatesNothingAtSteadyState()
    {
        var codec = new ReedSolomonCodec(dataShards: 2, parityShards: 1);
        var shards = MakeEncodedShards(codec, shardSize: 4 * 1024, seed: 201);

        codec
            .Verify(shards)
            .ShouldBeTrue();

        codec
            .Verify(shards)
            .ShouldBeTrue();

        var before = GC.GetAllocatedBytesForCurrentThread();
        var isValid = codec.Verify(shards);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        isValid.ShouldBeTrue();
        allocated.ShouldBe(0L, "Verify must not allocate on the serial steady-state path.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task DecodeAsync_WithMissingShards_DoesNotAllocatePerChunk(int maxConcurrentReads)
    {
        // Counts for the whole process, because an await can continue on another thread.
        const int ChunkSize = 64 * 1024;
        const int ChunkCount = 32;
        const int DataShards = 10;
        const int ParityShards = 4;
        const int SourceLength = ChunkSize * DataShards * ChunkCount;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var originalBytes = RandomBytes(SourceLength, seed: 1000);

        var shardStreams = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(originalBytes), shardStreams);

        var encodedBytes = ToShardBytes(shardStreams);
        var destinationBuffer = new byte[SourceLength];
        var options = new ReedSolomonStreamOptions { MaxConcurrentReads = maxConcurrentReads };

        // The first calls compile the code, and fill the array pool and the plan cache.
        await DecodeOnceAsync(encodedBytes, originalBytes.LongLength, codec, destinationBuffer, options);
        await DecodeOnceAsync(encodedBytes, originalBytes.LongLength, codec, destinationBuffer, options);

        CollectGarbage();

        var before = GC.GetTotalAllocatedBytes(precise: true);
        await DecodeOnceAsync(encodedBytes, originalBytes.LongLength, codec, destinationBuffer, options);
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;

        // One buffer per chunk and missing shard would take 32 x 2 x 64 KB = 4 MB.
        const long MaxAllocatedBytes = 2 * 1024 * 1024;
        allocated.ShouldBeLessThan(MaxAllocatedBytes,
            $"DecodeAsync allocated {allocated:N0} bytes over {ChunkCount} chunks; expected < {MaxAllocatedBytes:N0}.");
    }

    [Fact]
    public async Task VerifyAsync_DoesNotAllocatePerChunk()
    {
        const int ChunkSize = 64 * 1024;
        const int ChunkCount = 32;
        const int DataShards = 10;
        const int ParityShards = 4;
        const int SourceLength = ChunkSize * DataShards * ChunkCount;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var originalBytes = RandomBytes(SourceLength, seed: 1100);

        var shardStreams = NewShardStreams(codec.TotalShards);
        await codec.EncodeAsync(new MemoryStream(originalBytes), shardStreams);

        var encodedBytes = ToShardBytes(shardStreams);

        // The first calls compile the code and fill the array pool.
        (await VerifyOnceAsync(encodedBytes, codec)).ShouldBeTrue();
        (await VerifyOnceAsync(encodedBytes, codec)).ShouldBeTrue();

        CollectGarbage();

        var before = GC.GetTotalAllocatedBytes(precise: true);
        (await VerifyOnceAsync(encodedBytes, codec)).ShouldBeTrue();
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;

        const long MaxAllocatedBytes = 2 * 1024 * 1024;
        allocated.ShouldBeLessThan(MaxAllocatedBytes,
            $"VerifyAsync allocated {allocated:N0} bytes over {ChunkCount} chunks; expected < {MaxAllocatedBytes:N0}.");
    }

    [Fact]
    public void Reconstruct_AllocatesOnlyTheDocumentedRecoveryBuffers()
    {
        const int DataShards = 10;
        const int ParityShards = 4;
        const int ShardSize = 64 * 1024;
        const int WarmupRuns = 5;
        const int MissingIndex = 2;

        // For the array of inputs and the parallel dispatch.
        const int OtherAllocatedBytes = 4 * 1024;
        const int MaxAllocatedBytes = ShardSize + OtherAllocatedBytes;

        var codec = new ReedSolomonCodec(DataShards, ParityShards);
        var template = MakeEncodedShards(codec, ShardSize, seed: 300);

        for (var i = 0; i < WarmupRuns; i++)
        {
            var warm = DeepCopy(template);
            warm[MissingIndex] = null!;
            codec.Reconstruct(warm);
        }

        var shards = DeepCopy(template);
        shards[MissingIndex] = null!;

        var before = GC.GetAllocatedBytesForCurrentThread();
        codec.Reconstruct(shards);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.ShouldBeLessThan(MaxAllocatedBytes,
            $"Reconstruct allocated {allocated:N0} bytes (limit {MaxAllocatedBytes:N0}); "
            + $"the recovery buffer alone is {ShardSize:N0} B, anything past that is small-temp overhead.");
    }

    [Fact]
    public void ReconstructInto_DoesNotAllocateShards()
    {
        const int ShardSize = 64 * 1024;
        const int LostIndex = 2;

        // The lists of inputs and outputs, whatever the shard size.
        const int MaxAllocatedBytes = 2 * 1024;

        // One core, so that the limit does not depend on the parallel dispatch.
        var codec = new ReedSolomonCodec(
            dataShards: 10,
            parityShards: 4,
            new ReedSolomonOptions { MaxDegreeOfParallelism = 1 });
        var shards = MakeEncodedShards(codec, ShardSize, seed: 301);
        shards[LostIndex] = null!;

        var rebuilt = new byte[codec.TotalShards][];
        rebuilt[LostIndex] = new byte[ShardSize];
        codec.Reconstruct(shards, rebuilt);

        var before = GC.GetAllocatedBytesForCurrentThread();
        codec.Reconstruct(shards, rebuilt);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.ShouldBeLessThan(MaxAllocatedBytes);
    }

    private static void CollectGarbage()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static async Task DecodeOnceAsync(
        byte[][] encodedBytes,
        long originalLength,
        ReedSolomonCodec codec,
        byte[] destinationBuffer,
        ReedSolomonStreamOptions? options = null)
    {
        const int FirstMissingIndex = 0;
        const int SecondMissingIndex = 1;

        var readers = OpenShardReaders(encodedBytes, FirstMissingIndex, SecondMissingIndex);

        var destination = new MemoryStream(destinationBuffer, writable: true);
        destination.SetLength(0);
        await codec.DecodeAsync(readers, destination, originalLength, options);
    }

    private static Task<bool> VerifyOnceAsync(byte[][] encodedBytes, ReedSolomonCodec codec)
        => codec.VerifyAsync(OpenShardReaders(encodedBytes)!);
}
