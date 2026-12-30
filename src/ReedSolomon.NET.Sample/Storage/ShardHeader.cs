using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// The first bytes of every shard file: which shard it is, and of which set. Every shard
/// has its own copy, so no other file is needed to restore the original.
/// </summary>
/// <remarks>
/// It is JSON text, filled up with spaces, with its SHA-256 in the last bytes.
/// </remarks>
public sealed record ShardHeader(
    [property: JsonRequired] int ShardIndex,
    [property: JsonRequired] ShardMetadata Set)
{
    public const int Length = 4096;
    private const int JsonLength = Length - SHA256.HashSizeInBytes;

    private static readonly JsonSerializerOptions JsonOptions = new() { RespectNullableAnnotations = true };

    public byte[] ToBytes()
    {
        Set.Validate();

        var json = JsonSerializer.SerializeToUtf8Bytes(this, JsonOptions);
        if (json.Length > JsonLength)
        {
            throw new InvalidDataException("The shard header is too long. Use a shorter filename.");
        }

        var bytes = new byte[Length];
        bytes.AsSpan(json.Length).Fill((byte)' ');
        json.CopyTo(bytes, index: 0);
        SHA256.HashData(bytes.AsSpan(0, JsonLength), bytes.AsSpan(JsonLength));

        return bytes;
    }

    /// <exception cref="InvalidDataException">The bytes are damaged, or they are not a shard header.</exception>
    public static ShardHeader Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Length || Hashing.Matches(bytes[..JsonLength], bytes[JsonLength..]) is false)
        {
            throw new InvalidDataException("The shard header is damaged.");
        }

        try
        {
            var header = JsonSerializer.Deserialize<ShardHeader>(bytes[..JsonLength], JsonOptions)
                ?? throw new InvalidDataException("The shard header is empty.");
            header.Set.Validate();

            return header;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The shard header is not valid.", exception);
        }
    }
}
