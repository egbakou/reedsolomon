using ReedSolomon.NET.Internal.Multiplication;

namespace ReedSolomon.NET.Tests.Contracts;

/// <summary>
/// Every pooled buffer must go back to the pool. One that does not changes no result,
/// so only counting them shows it.
/// </summary>
[Collection(nameof(AllocationTestCollection))]
public class PooledBufferTests
{
    /// <summary>
    /// A leak grows with the number of calls. That sets it apart from the few buffers
    /// that the runtime and the test runner may hold at the same time.
    /// </summary>
    private const int CallCount = 50;

    private const int DataShards = 4;
    private const int ParityShards = 2;

    private readonly ReedSolomonCodec _codec = new(DataShards, ParityShards);

    [Fact]
    public async Task Verify_ReturnsEveryBuffer()
    {
        var shards = MakeEncodedShards(_codec, shardSize: 4 * 1024, seed: 800);

        await AssertReturnsEveryBufferAsync(() => Task.FromResult(_codec.Verify(shards)));
    }

    [Fact]
    public async Task Encode_ReturnsEveryBuffer_ForShardsLargerThanTheCaches()
    {
        Assert.SkipUnless(TileBuffer.IsSupported, "Only CPUs with AVX2 use pooled buffers to encode.");

        // Enough shards and bytes to buffer both the inputs and the outputs.
        const int DataShards = 24;
        const int ParityShards = 7;
        const int ShardSize = 32 * 1024 * 1024 / DataShards;

        var codec = new ReedSolomonCodec(
            DataShards,
            ParityShards,
            new ReedSolomonOptions { MaxDegreeOfParallelism = 2 });

        var shards = MakeShards(DataShards, ParityShards, ShardSize, seed: 801);

        await AssertReturnsEveryBufferAsync(() =>
        {
            codec.Encode(shards);

            return Task.CompletedTask;
        });
    }

    private static async Task AssertReturnsEveryBufferAsync(Func<Task> callAsync)
    {
        using var counter = new PooledBufferCounter();

        for (var i = 0; i < CallCount; i++)
        {
            await callAsync();
        }

        counter.RentedCount.ShouldBeGreaterThanOrEqualTo(CallCount, "the call must rent buffers to prove anything");

        // Below zero, a buffer went back twice, and two callers could then get the same one.
        counter.MissingCount.ShouldBeInRange(-CallCount + 1, CallCount - 1, $"missing buffers after {CallCount} calls");
    }
}
