namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// What one pass of <see cref="TableKernel"/> writes to its outputs. The JIT
/// compiles the loop once per implementation, without the branches that do not
/// apply to it.
/// </summary>
internal interface IKernelPass
{
    static abstract bool Overwrites { get; }

    static abstract bool MultipliesSecondInput { get; }

    /// <summary>
    /// Never true together with <see cref="MultipliesSecondInput"/>.
    /// </summary>
    static abstract bool MultipliesDifference { get; }
}
