using ReedSolomon.NET.Sample.Demos;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Renders the in-memory byte-array walkthrough: source facts + a step/result table.
/// </summary>
public sealed class InMemoryCommand : Command<InMemoryCommand.Settings>
{
    public sealed class Settings : CommandSettings;

    public override int Execute(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        AnsiConsole.Write(new Rule("[yellow]In-memory byte-array API[/]").LeftJustified());

        var steps = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Step")
            .AddColumn(new TableColumn("Result").Centered());

        var allVerified = true;
        var summary = InMemoryExample.Run((step, verified) =>
        {
            allVerified &= verified;
            steps.AddRow(step, verified ? "[green]verified[/]" : "[red]failed[/]");
        });

        var info = new Table()
            .Border(TableBorder.Rounded)
            .HideHeaders()
            .AddColumn("Field")
            .AddColumn("Value");

        info.AddRow("Source", $"{summary.OriginalBytes:N0} bytes");
        info.AddRow("Erasure code", $"{summary.DataShards} data + {summary.ParityShards} parity shards");
        info.AddRow("Shard size", $"{summary.ShardBytes:N0} bytes x {summary.DataShards + summary.ParityShards}");

        AnsiConsole.Write(info);
        AnsiConsole.MarkupLineInterpolated($"[grey]Source    SHA-256:[/] {summary.SourceSha256}");
        AnsiConsole.MarkupLineInterpolated($"[grey]Recovered SHA-256:[/] {summary.RecoveredSha256}");
        AnsiConsole.WriteLine();
        AnsiConsole.Write(steps);

        return allVerified ? 0 : 1;
    }
}
