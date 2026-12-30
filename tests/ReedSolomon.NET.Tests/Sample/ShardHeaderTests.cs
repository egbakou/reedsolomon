using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Tests.Sample;

public class ShardHeaderTests
{
    private static readonly ShardMetadata Metadata = new(
        DataShards: 4,
        ParityShards: 2,
        OriginalLength: 1024,
        ChunkSize: 4096,
        Sha256: new string('A', 64),
        OriginalFileName: "source.bin");

    [Fact]
    public void Header_FindsADamagedByte()
    {
        var bytes = new ShardHeader(ShardIndex: 3, Metadata).ToBytes();

        ShardHeader.Parse(bytes)
            .ShouldBe(new ShardHeader(ShardIndex: 3, Metadata));

        bytes[20] ^= 1;
        Should.Throw<InvalidDataException>(() => ShardHeader.Parse(bytes));
    }

    [Theory]
    [InlineData("Version", "2")]
    [InlineData("Version", null)]
    [InlineData("Algorithm", "\"unknown\"")]
    [InlineData("DataShards", "2147483647")]
    [InlineData("ParityShards", "0")]
    [InlineData("OriginalLength", "-1")]
    [InlineData("OriginalLength", null)]
    [InlineData("ChunkSize", "2147483647")]
    [InlineData("Sha256", "\"invalid\"")]
    [InlineData("OriginalFileName", "\"../outside.bin\"")]
    [InlineData("OriginalFileName", "\"..\\\\outside.bin\"")]
    [InlineData("OriginalFileName", "\"/outside.bin\"")]
    [InlineData("OriginalFileName", "\"C:outside.bin\"")]
    [InlineData("OriginalFileName", "null")]
    public void Header_RejectsInvalidOrMissingFields(string property, string? json)
    {
        var header = new ShardHeader(ShardIndex: 0, Metadata).ToBytes();
        var text = Encoding.UTF8.GetString(header, 0, header.Length - SHA256.HashSizeInBytes);
        var node = JsonNode.Parse(text)!;
        var set = node["Set"]!.AsObject();

        if (json is null)
        {
            set.Remove(property);
        }
        else
        {
            set[property] = JsonNode.Parse(json);
        }

        var changedHeader = CreateHeader(node.ToJsonString());

        Should.Throw<InvalidDataException>(() => ShardHeader.Parse(changedHeader));
    }

    [Fact]
    public void Header_ReportsMalformedJsonAsInvalidData()
    {
        var header = CreateHeader("{");

        Should.Throw<InvalidDataException>(() => ShardHeader.Parse(header));
    }

    private static byte[] CreateHeader(string json)
    {
        var text = json.PadRight(ShardHeader.Length - SHA256.HashSizeInBytes);
        var content = Encoding.UTF8.GetBytes(text);

        return [.. content, .. SHA256.HashData(content)];
    }
}
