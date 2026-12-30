using ReedSolomon.NET.Sample.Storage;
using Spectre.Console;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Shows which shards of a set are good.
/// </summary>
internal static class ShardStatesTable
{
    /// <param name="metadata">The set.</param>
    /// <param name="states">The state of each shard.</param>
    /// <param name="damagedChunks">How many chunks of each shard are damaged.</param>
    public static void Render(ShardMetadata metadata, ShardState[] states, long[] damagedChunks)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Shard")
            .AddColumn("Role")
            .AddColumn(new TableColumn("Status").Centered());

        for (var i = 0; i < states.Length; i++)
        {
            var role = i < metadata.DataShards ? "[blue]data[/]" : "[magenta]parity[/]";
            var status = states[i] switch
            {
                ShardState.Ok => "[green]ok[/]",
                ShardState.Corrupt when damagedChunks[i] > 0
                    => $"[red]corrupt ({damagedChunks[i]} of {metadata.StripeCount} chunks)[/]",
                ShardState.Corrupt => "[red]corrupt[/]",
                ShardState.Unreadable => "[red]unreadable[/]",
                _ => "[grey]missing[/]",
            };
            table.AddRow($"shard.{i:D2}", role, status);
        }

        AnsiConsole.Write(table);
    }
}
