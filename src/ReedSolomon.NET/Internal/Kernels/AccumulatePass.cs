namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// <c>output ^= a x inputA ^ b x inputB</c>
/// </summary>
internal readonly struct AccumulatePass : IKernelPass
{
    public static bool Overwrites => false;

    public static bool MultipliesSecondInput => true;

    public static bool MultipliesDifference => false;
}
