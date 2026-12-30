using Microsoft.Win32.SafeHandles;

namespace ReedSolomon.NET.Sample.Storage;

/// <summary>
/// Opens files for reading while another program uses them, for example a mounted disk
/// image. On Linux and macOS this also needs the <c>System.IO.DisableFileLocking</c>
/// setting of the project.
/// </summary>
internal static class SharedFile
{
    private const FileShare AllowEverything = FileShare.ReadWrite | FileShare.Delete;
    private const FileOptions Options = FileOptions.Asynchronous | FileOptions.SequentialScan;
    private const int NoBuffer = 0;

    public static SafeFileHandle OpenHandle(string path)
        => File.OpenHandle(path, FileMode.Open, FileAccess.Read, AllowEverything, Options);

    public static FileStream OpenStream(string path)
        => new(path, FileMode.Open, FileAccess.Read, AllowEverything, NoBuffer, Options);
}
