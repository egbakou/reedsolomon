using System.Runtime.CompilerServices;
using PublicApiGenerator;

namespace ReedSolomon.NET.Tests.PublicApi;

/// <summary>
/// Fails on any change to the public API until
/// <c>PublicApi/ReedSolomon.NET.approved.txt</c> is updated on purpose.
/// </summary>
public class PublicApiSnapshotTests
{
    [Fact]
    public void PublicApi_MatchesApprovedBaseline()
    {
        // Assembly attributes change with the SDK, and are not part of the API.
        var options = new ApiGeneratorOptions { IncludeAssemblyAttributes = false };
        var publicApi = typeof(ReedSolomonCodec).Assembly.GeneratePublicApi(options);

        var baselineDirectory = GetBaselineDirectory();
        var approvedFile = Path.Combine(baselineDirectory, "ReedSolomon.NET.approved.txt");
        var receivedFile = Path.Combine(baselineDirectory, "ReedSolomon.NET.received.txt");

        var approved = File.Exists(approvedFile) ? File.ReadAllText(approvedFile) : string.Empty;

        if (Normalize(publicApi) == Normalize(approved))
        {
            File.Delete(receivedFile);

            return;
        }

        File.WriteAllText(receivedFile, publicApi);
        throw new ShouldAssertException(
            $"The public API surface changed. Review the diff between{Environment.NewLine}"
            + $"  approved: {approvedFile}{Environment.NewLine}"
            + $"  received: {receivedFile}{Environment.NewLine}"
            + "If the change is intentional, copy received over approved and commit both the code and the baseline.");
    }

    private static string Normalize(string text)
        => text
            .Replace("\r\n", "\n")
            .Trim();

    // Next to the test sources, not in bin, so that Git tracks the baseline.
    private static string GetBaselineDirectory([CallerFilePath] string thisFile = "")
        => Path.GetDirectoryName(thisFile)!;
}
