namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// <c>output = a x inputA ^ b x inputB</c>
/// </summary>
internal readonly struct OverwritePass : IKernelPass
{
    public static bool Overwrites => true;

    public static bool MultipliesSecondInput => true;

    public static bool MultipliesDifference => false;
}
