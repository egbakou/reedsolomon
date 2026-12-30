using ReedSolomon.NET.Sample.Storage;

namespace ReedSolomon.NET.Tests.Sample;

public class FileNamesTests
{
    [Theory]
    [InlineData("file.bin", "file.bin")]
    [InlineData("..\\..\\evil.txt", "evil.txt")]
    [InlineData("../../evil.txt", "evil.txt")]
    [InlineData("/etc/passwd", "passwd")]
    [InlineData("C:evil.txt", "C_evil.txt")]
    [InlineData("a\\..", null)]
    [InlineData("..", null)]
    [InlineData("dir/", null)]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void FromUntrustedPath_NeverLeavesTheDirectory(string? path, string? expected)
        => FileNames.FromUntrustedPath(path)
            .ShouldBe(expected);
}
