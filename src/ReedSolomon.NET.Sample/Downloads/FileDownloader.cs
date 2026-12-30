using System.Diagnostics;
using Downloader;

namespace ReedSolomon.NET.Sample.Downloads;

/// <summary>
/// Downloads a file with the <see href="https://github.com/bezzad/Downloader">Downloader</see> package.
/// </summary>
public static class FileDownloader
{
    /// <summary>
    /// Asks the server for the name and the size of a file without downloading it.
    /// Returns null when it does not answer.
    /// </summary>
    public static async Task<RemoteFileProbe?> ProbeAsync(string url, CancellationToken cancellationToken = default)
    {
        try
        {
            var file = await new DownloadService().GetFileInfoAsync(url, cancellationToken);
            var fileName = string.IsNullOrWhiteSpace(file.FileName) ? null : file.FileName;

            return new RemoteFileProbe(fileName, file.FileSize, file.SupportsRange);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested is false)
        {
            // The download that follows reports the error.
            return null;
        }
    }

    public static async Task<DownloadResult> DownloadAsync(
        string url,
        string destinationPath,
        Action<DownloadProgress>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(destinationPath);
        if (string.IsNullOrEmpty(directory) is false)
        {
            Directory.CreateDirectory(directory);
        }

        var configuration = new DownloadConfiguration { ChunkCount = 8, ParallelDownload = true };
        var downloader = new DownloadService(configuration);

        Exception? failure = null;
        downloader.DownloadFileCompleted += (_, completed) => failure = completed.Error;
        if (onProgress is not null)
        {
            downloader.DownloadProgressChanged += (_, progress) =>
                onProgress(new DownloadProgress(progress.ReceivedBytesSize, progress.TotalBytesToReceive));
        }

        var stopwatch = Stopwatch.StartNew();

        await using (cancellationToken.Register(downloader.CancelAsync))
        {
            await downloader.DownloadFileTaskAsync(url, destinationPath, cancellationToken);
        }

        stopwatch.Stop();
        cancellationToken.ThrowIfCancellationRequested();

        if (failure is not null)
        {
            throw failure;
        }

        if (File.Exists(destinationPath) is false)
        {
            throw new IOException($"Download did not produce a file for '{url}'.");
        }

        var downloadedBytes = new FileInfo(destinationPath).Length;

        return new DownloadResult(downloadedBytes, stopwatch.Elapsed);
    }
}
