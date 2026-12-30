namespace ReedSolomon.NET.Benchmark.Throughput;

/// <summary>
/// Implemented by every benchmark scenario, so that <see cref="ThroughputColumn"/>
/// can compute the throughput.
/// </summary>
public interface IThroughputScenario
{
    /// <summary>
    /// The number of bytes that one call of the benchmark counts as processed.
    /// </summary>
    long BytesPerOp { get; }
}
