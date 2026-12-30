namespace ReedSolomon.NET.Tests.Contracts;

/// <summary>
/// Runs without other tests, because <see cref="GC.GetTotalAllocatedBytes(bool)"/> counts
/// the allocations of the whole process.
/// </summary>
[CollectionDefinition(nameof(AllocationTestCollection), DisableParallelization = true)]
public sealed class AllocationTestCollection;
