using System.Text.Json.Serialization;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Everything needed to decode a shard set. Every shard stores it in its <see cref="ShardHeader"/>.
/// </summary>
public sealed record ShardMetadata(
    [property: JsonRequired] int DataShards,
    [property: JsonRequired] int ParityShards,
    [property: JsonRequired] long OriginalLength,
    [property: JsonRequired] int ChunkSize,
    [property: JsonRequired] string Sha256,
    [property: JsonRequired] string OriginalFileName)
{
    public const int MaxChunkSize = 4 * 1024 * 1024;

    private const int CurrentVersion = 1;
    private const string AlgorithmName = "Reed-Solomon GF(2^8)";
    private const int MaxTotalShards = 256;
    private const int Sha256HexLength = 64;

    [JsonRequired]
    public int Version { get; init; } = CurrentVersion;

    [JsonRequired]
    public string Algorithm { get; init; } = AlgorithmName;

    [JsonIgnore]
    public int TotalShards => DataShards + ParityShards;

    /// <summary>
    /// How many chunks each shard has.
    /// </summary>
    [JsonIgnore]
    public long StripeCount
    {
        get
        {
            var fullStripes = OriginalLength / DataPerStripe;
            var hasPartialStripe = OriginalLength % DataPerStripe != 0;

            return hasPartialStripe ? fullStripes + 1 : fullStripes;
        }
    }

    private long DataPerStripe => (long)ChunkSize * DataShards;

    /// <summary>
    /// The length of the chunks in a stripe. The data fills one shard after the other, so
    /// they are shorter than <see cref="ChunkSize"/> only when the rest of the file fits in one.
    /// </summary>
    public int GetChunkLength(long stripeIndex)
    {
        var remainingData = OriginalLength - stripeIndex * DataPerStripe;

        return (int)Math.Min(remainingData, ChunkSize);
    }

    internal void Validate()
    {
        if (Version != CurrentVersion || string.Equals(Algorithm, AlgorithmName, StringComparison.Ordinal) is false)
        {
            throw new InvalidDataException("Unsupported shard metadata version or algorithm.");
        }

        var hasValidCounts = DataShards > 0 && ParityShards > 0 && (long)DataShards + ParityShards <= MaxTotalShards;
        var hasValidChunkSize = ChunkSize is > 0 and <= MaxChunkSize;
        if (hasValidCounts is false || hasValidChunkSize is false || OriginalLength < 0)
        {
            throw new InvalidDataException("Invalid shard counts, original length, or chunk size.");
        }

        // Reject separators from both Windows and Unix, regardless of where
        // the shard set is decoded. The metadata records a filename, not a path.
        if (string.IsNullOrWhiteSpace(OriginalFileName) || OriginalFileName is "." or ".."
            || OriginalFileName.IndexOfAny(['/', '\\', ':']) >= 0
            || OriginalFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidDataException("The original filename must be a single valid filename.");
        }

        if (Sha256.Length != Sha256HexLength || Sha256.All(Uri.IsHexDigit) is false)
        {
            throw new InvalidDataException("The SHA-256 of the original is not valid.");
        }
    }
}
