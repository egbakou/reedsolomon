using ReedSolomon.NET.Sample.Storage;
using ReedSolomon.NET.Sample.Workflows;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Checks each chunk against its SHA-256, and the parity against the data.
/// </summary>
public sealed class VerifyCommand : AsyncCommand<ShardDirectorySettings>
{
    public override async Task<int> ExecuteAsync(
        CommandContext context,
        ShardDirectorySettings settings,
        CancellationToken cancellationToken)
    {
        InspectionReport report;
        try
        {
            report = await AnsiConsole.Status()
                .StartAsync(
                    "Checking every chunk...",
                    async _ => await ShardInspector.InspectAsync(settings.ShardDirectory, cancellationToken));
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or InvalidDataException)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Error:[/] {exception.Message}");

            return 1;
        }

        ShardStatesTable.Render(report.Metadata, report.States, report.DamagedChunks);

        var goodShards = report.States.Count(state => state == ShardState.Ok);
        AnsiConsole.MarkupLineInterpolated($"[grey]{goodShards} ok, {DamageSummary.DescribeDamage(report.States)}.[/]");

        if (report.IsRecoverable)
        {
            // Finds a set whose chunks and checksums were both changed.
            var parityCheck = report.IsConsistent
                ? "[green]Parity check:[/] the parity matches the data."
                : $"[red]Parity check:[/] the parity does NOT match the data in {report.InconsistentStripes} part(s).";
            AnsiConsole.MarkupLine(parityCheck);
        }

        var verdict = report.IsRecoverable
            ? "[green]Recoverable - every part of the file has enough good chunks[/]"
            : $"[red]NOT recoverable - {report.UnrecoverableStripes} part(s) of the file have too much damage[/]";
        AnsiConsole.Write(new Rule(verdict).LeftJustified());

        if (report.IsRecoverable && report.IsConsistent && goodShards < report.States.Length)
        {
            AnsiConsole.MarkupLine("[grey]Run 'repair' to rebuild the damaged shards.[/]");
        }

        return report.IsRecoverable && report.IsConsistent ? 0 : 1;
    }
}
