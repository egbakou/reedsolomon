using System.ComponentModel;
using ReedSolomon.NET.Sample.Demos;
using ReedSolomon.NET.Sample.Downloads;
using ReedSolomon.NET.Sample.Storage;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Downloads a file from a URL, then runs the streaming round-trip self-test on it.
/// </summary>
public sealed class RemoteCommand : AsyncCommand<RemoteCommand.Settings>
{
    public sealed class Settings : ShardShapeSettings
    {
        [CommandOption("-u|--url <URL>")]
        [Description("File URL to download (default: a 10 MB OVH test file).")]
        [DefaultValue("https://proof.ovh.net/files/10Mb.dat")]
        public string Url { get; set; } = string.Empty;

        [CommandOption("-w|--work-dir <DIR>")]
        [Description("Where to download + build shards (default: a temp folder).")]
        public string? WorkDirectory { get; set; }
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context,
        Settings settings,
        CancellationToken cancellationToken)
    {
        var workDirectory = settings.WorkDirectory ?? Path.Combine(Path.GetTempPath(), "reedsolomon-remote");
        Directory.CreateDirectory(workDirectory);

        var probe = await AnsiConsole.Status()
            .StartAsync(
                "Probing remote file...",
                async _ => await FileDownloader.ProbeAsync(settings.Url, cancellationToken));

        if (probe is not null)
        {
            var name = probe.FileName ?? "(no name)";
            var size = probe.FileSize > 0 ? Format.Bytes(probe.FileSize) : "unknown size";
            var rangeSupport = probe.SupportsRange ? "supported" : "not supported";

            AnsiConsole.MarkupLineInterpolated(
                $"[grey]Remote file:[/] {name} - {size}, ranged downloads {rangeSupport}.");
        }

        var fileName = FileNames.FromUntrustedPath(probe?.FileName) ?? FileNameFromUrl(settings.Url);
        var downloadedFile = Path.Combine(workDirectory, fileName);

        DownloadResult download;
        try
        {
            download = await DownloadWithProgressAsync(
                settings.Url,
                filePath: downloadedFile,
                knownSize: probe?.FileSize ?? 0,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Download failed:[/] {exception.Message}");

            return 1;
        }

        var downloadedSize = Format.Bytes(download.Bytes);
        var duration = Format.Duration(download.Elapsed);
        var speed = Format.Bytes((long)download.AverageBytesPerSecond);

        AnsiConsole.MarkupLineInterpolated(
            $"[green]PASS[/] Downloaded {fileName} ({downloadedSize}) in {duration} ({speed}/s).");

        AnsiConsole.WriteLine();

        var shardDirectory = Path.Combine(workDirectory, "shards");
        var result = await AnsiConsole.Status()
            .StartAsync(
                "Encoding, dropping shards, reconstructing...",
                async _ => await StreamingRoundTrip.RunAsync(
                    downloadedFile,
                    shardDirectory,
                    settings.DataShards,
                    settings.ParityShards,
                    cancellationToken));

        RoundTripReport.Render(result);

        return result.Recovered ? 0 : 2;
    }

    private static async Task<DownloadResult> DownloadWithProgressAsync(
        string url,
        string filePath,
        long knownSize,
        CancellationToken cancellationToken)
    {
        DownloadResult result = null!;
        await AnsiConsole.Progress()
            .Columns(
                new TaskDescriptionColumn(),
                new ProgressBarColumn(),
                new PercentageColumn(),
                new DownloadedColumn(),
                new TransferSpeedColumn(),
                new RemainingTimeColumn(),
                new SpinnerColumn())
            .StartAsync(async progressContext =>
            {
                var task = progressContext.AddTask("[green]Downloading[/]", maxValue: Math.Max(knownSize, 1));
                result = await FileDownloader.DownloadAsync(
                    url,
                    destinationPath: filePath,
                    progress =>
                    {
                        if (progress.TotalBytes > 0)
                        {
                            task.MaxValue = progress.TotalBytes;
                        }

                        task.Value = progress.ReceivedBytes;
                    },
                    cancellationToken);

                task.Value = task.MaxValue;
            });

        return result;
    }

    private static string FileNameFromUrl(string url)
    {
        var path = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.LocalPath : null;

        return FileNames.FromUntrustedPath(path) ?? "download.bin";
    }
}
