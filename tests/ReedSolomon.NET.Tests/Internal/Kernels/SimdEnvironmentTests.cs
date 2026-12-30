using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
using ReedSolomon.NET.Internal.Kernels;

namespace ReedSolomon.NET.Tests.Internal.Kernels;

public class SimdEnvironmentTests
{
    [Fact]
    public void RuntimeExposesTheBackendRequiredByCi()
    {
        var expected = Environment.GetEnvironmentVariable("REEDSOLOMON_EXPECTED_SIMD");
        Assert.SkipWhen(expected is null, "REEDSOLOMON_EXPECTED_SIMD is not set.");

        var actual = FindBackend();
        actual.ShouldBe(expected);
    }

    // In the order in which the kernels are chosen, so that CI notices when it tests a
    // slower one than intended.
    private static string FindBackend()
    {
        if (Gfni512.IsSupported)
        {
            return "gfni512";
        }

        if (Gfni256.IsSupported)
        {
            return "gfni256";
        }

        if (Avx2.IsSupported)
        {
            return "avx2";
        }

        if (Ssse3.IsSupported)
        {
            return "ssse3";
        }

        if (AdvSimd.Arm64.IsSupported)
        {
            return "neon";
        }

        return "scalar";
    }
}
