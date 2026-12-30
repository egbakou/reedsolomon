using System.ComponentModel;
using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Encodes a file into shard files + metadata, with a progress bar.
/// </summary>
public sealed class EncodeCommand : AsyncCommand<EncodeCommand.Settings>
{
    public sealed class Settings : ShardShapeSettings
    {
        [CommandOption("-s|--source <FILE>")]
        [Description("File to encode.")]
        public string Source { get; set; } = string.Empty;

        [CommandOption("-d|--shard-dir <DIR>")]
        [Description("Directory to write the shard.NN files into.")]
        public string ShardDirectory { get; set; } = string.Empty;

        public override ValidationResult Validate()
        {
            if (string.IsNullOrWhiteSpace(Source))
            {
                return ValidationResult.Error("--source (-s) is required.");
            }

            return string.IsNullOrWhiteSpace(ShardDirectory)
                ? ValidationResult.Error("--shard-dir (-d) is required.")
                : base.Validate();
        }
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context,
        Settings settings,
        CancellationToken cancellationToken)
    {
        if (File.Exists(settings.Source) is false)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Error:[/] source file not found: {settings.Source}");

            return 1;
        }

        ShardMetadata metadata = null!;
        try
        {
            await AnsiConsole.Progress()
                .Columns(
                    new TaskDescriptionColumn(),
                    new ProgressBarColumn(),
                    new PercentageColumn(),
                    new DownloadedColumn(),
                    new RemainingTimeColumn(),
                    new SpinnerColumn())
                .StartAsync(async progressContext =>
                {
                    // Not FileInfo, which returns the length of a link instead of its target.
                    using var source = SharedFile.OpenHandle(settings.Source);
                    var sourceLength = RandomAccess.GetLength(source);
                    var task = progressContext.AddTask("[green]Encoding[/]", maxValue: Math.Max(sourceLength, 1));

                    metadata = await FileEncoder.EncodeAsync(
                        settings.Source,
                        settings.ShardDirectory,
                        settings.DataShards,
                        settings.ParityShards,
                        onBytesRead: bytesRead => task.Value = bytesRead,
                        cancellationToken);

                    task.Value = task.MaxValue;
                });
        }
        catch (Exception exception) when (exception is ArgumentException or IOException
            or UnauthorizedAccessException
            or InvalidDataException)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Error:[/] {exception.Message}");

            return 1;
        }

        Render(settings.ShardDirectory, metadata);

        return 0;
    }

    private static void Render(string shardDirectory, ShardMetadata metadata)
    {
        AnsiConsole.WriteLine();

        var originalSize = Format.Bytes(metadata.OriginalLength);
        AnsiConsole.MarkupLineInterpolated(
            $"[green]PASS[/] Encoded {metadata.OriginalFileName} ({originalSize}) into {metadata.TotalShards} shards.");

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Shard")
            .AddColumn("Role")
            .AddColumn(new TableColumn("Size").RightAligned());

        for (var index = 0; index < metadata.TotalShards; index++)
        {
            var shardFile = new FileInfo(ShardDirectory.ShardPath(shardDirectory, index));
            var role = index < metadata.DataShards ? "[blue]data[/]" : "[magenta]parity[/]";
            table.AddRow($"shard.{index:D2}", role, Format.Bytes(shardFile.Length));
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLineInterpolated($"[grey]Source SHA-256:[/] {metadata.Sha256}");
        AnsiConsole.MarkupLine("[grey]Delete a couple of shard files, then run 'decode'.[/]");
    }
}
