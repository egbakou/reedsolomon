using System.Security.Cryptography;

namespace ReedSolomon.NET.Sample.Storage;

internal static class Hashing
{
    public static string Sha256(ReadOnlySpan<byte> data)
        => Convert.ToHexString(SHA256.HashData(data));

    public static bool Matches(ReadOnlySpan<byte> data, ReadOnlySpan<byte> sha256)
        => SHA256
            .HashData(data)
            .AsSpan()
            .SequenceEqual(sha256);

    public static bool AreEqual(string firstHash, string secondHash)
        => string.Equals(firstHash, secondHash, StringComparison.OrdinalIgnoreCase);
}
