using System.ComponentModel;
using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Restores a file from its shards, without the lost and corrupt parts, and verifies the result.
/// </summary>
public sealed class DecodeCommand : AsyncCommand<DecodeCommand.Settings>
{
    public sealed class Settings : ShardDirectorySettings
    {
        [CommandOption("-o|--output <FILE>")]
        [Description("Where to write the reconstructed file (default: the original filename, in the shard dir).")]
        public string Output { get; set; } = string.Empty;
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context,
        Settings settings,
        CancellationToken cancellationToken)
    {
        var outputFile = string.IsNullOrWhiteSpace(settings.Output) ? null : settings.Output;

        DecodeResult result;
        try
        {
            result = await AnsiConsole.Status()
                .StartAsync(
                    "Checking and restoring...",
                    async _ => await FileDecoder.DecodeAsync(settings.ShardDirectory, outputFile, cancellationToken));
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or InvalidDataException
            or InvalidOperationException)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Cannot reconstruct:[/] {exception.Message}");

            return 1;
        }

        var metadata = result.Metadata;
        if (result.IntegrityVerified is false)
        {
            AnsiConsole.MarkupLine("[red]FAIL integrity check FAILED - output was not replaced.[/]");
            AnsiConsole.MarkupLineInterpolated($"[grey]Expected SHA-256:[/] {metadata.Sha256}");
            AnsiConsole.MarkupLineInterpolated($"[grey]Recovered SHA-256:[/] {result.RecoveredSha256}");

            return 2;
        }

        var fileName = Path.GetFileName(result.OutputPath);
        var size = Format.Bytes(metadata.OriginalLength);
        AnsiConsole.MarkupLineInterpolated($"[green]PASS[/] Restored {fileName} ({size}).");

        if (result.RebuiltChunks > 0 || result.States.Any(state => state != ShardState.Ok))
        {
            AnsiConsole.MarkupLineInterpolated(
                $"[yellow]Some shards are lost or corrupt: {result.RebuiltChunks} chunk(s) of the data were rebuilt.[/]");
            AnsiConsole.MarkupLine("[yellow]Run 'verify' to see which ones, or 'repair' to rebuild them.[/]");
        }

        AnsiConsole.MarkupLineInterpolated($"[grey]Original SHA-256:[/] {metadata.Sha256}");
        AnsiConsole.MarkupLineInterpolated($"[grey]Restored SHA-256:[/] {result.RecoveredSha256}");
        AnsiConsole.MarkupLineInterpolated($"[grey]Output file:[/] {result.OutputPath}");
        AnsiConsole.MarkupLine("[green]PASS integrity verified - hashes match.[/]");

        return 0;
    }
}
