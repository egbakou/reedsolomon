namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// <c>output ^= a x (inputA ^ inputB)</c>. When one input shard changes from A to
/// B, this updates the output with half the work of two products.
/// </summary>
internal readonly struct DifferencePass : IKernelPass
{
    public static bool Overwrites => false;

    public static bool MultipliesSecondInput => false;

    public static bool MultipliesDifference => true;
}
