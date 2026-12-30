namespace ReedSolomon.NET.Internal.Kernels;

/// <summary>
/// <c>output ^= a x inputA</c>. For the last input when their number is odd.
/// </summary>
internal readonly struct SingleInputPass : IKernelPass
{
    public static bool Overwrites => false;

    public static bool MultipliesSecondInput => false;

    public static bool MultipliesDifference => false;
}
