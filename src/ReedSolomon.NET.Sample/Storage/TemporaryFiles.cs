namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Temporary files next to the files they will replace. They are on the same volume, so
/// putting them in place is a rename.
/// </summary>
internal static class TemporaryFiles
{
    public static string CreateDirectory(string parentDirectory)
    {
        var path = CreatePath(parentDirectory);

        return Directory.CreateDirectory(path).FullName;
    }

    public static string CreatePath(string parentDirectory)
        => Path.Combine(parentDirectory, $".reedsolomon-{Guid.NewGuid():N}.tmp");

    /// <summary>
    /// Deletes a file or a directory. A failure leaves it there, because it must not hide
    /// the result of the work before it.
    /// </summary>
    public static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
            else
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The name shows that the file is temporary.
        }
    }

    /// <summary>
    /// Waits until the file is on the disk. <see cref="FileStream.FlushAsync(CancellationToken)"/>
    /// does not, and there is no other async method for it.
    /// </summary>
    public static void FlushToDisk(FileStream file)
        => file.Flush(flushToDisk: true);
}
