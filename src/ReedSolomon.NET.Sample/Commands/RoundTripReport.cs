using ReedSolomon.NET.Sample.Demos;
using Spectre.Console;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Shows a <see cref="RoundTripResult"/>.
/// </summary>
internal static class RoundTripReport
{
    public static void Render(RoundTripResult result)
    {
        RenderSummary(result);
        RenderThroughput(result);

        AnsiConsole.MarkupLineInterpolated($"[grey]Source        SHA-256:[/] {result.Metadata.Sha256}");
        AnsiConsole.MarkupLineInterpolated($"[grey]Reconstructed SHA-256:[/] {result.ReconstructedHash}");
        AnsiConsole.MarkupLineInterpolated($"[grey]Reconstructed file:[/] {result.ReconstructedPath}");
        AnsiConsole.WriteLine();

        var verdict = result.Recovered
            ? "[green]PASS - recovered byte-for-byte[/]"
            : "[red]FAIL - hashes differ[/]";
        AnsiConsole.Write(new Rule(verdict).LeftJustified());
    }

    private static void RenderSummary(RoundTripResult result)
    {
        var metadata = result.Metadata;
        var shardPlan = $"{metadata.DataShards} data + {metadata.ParityShards} parity ({metadata.TotalShards} total)";

        var table = new Table()
            .Border(TableBorder.Rounded)
            .HideHeaders();
        table.AddColumn("Field");
        table.AddColumn("Value");

        table.AddRow("Source", Markup.Escape(result.SourcePath));
        table.AddRow("Size", Format.Bytes(metadata.OriginalLength));
        table.AddRow("Shard plan", shardPlan);
        table.AddRow("Chunk size", $"{Format.Bytes(metadata.ChunkSize)} per shard");
        table.AddRow("Dropped shards", string.Join(", ", result.DroppedShards));

        AnsiConsole.Write(table);
    }

    private static void RenderThroughput(RoundTripResult result)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Phase")
            .AddColumn(new TableColumn("Time").RightAligned())
            .AddColumn(new TableColumn("Throughput").RightAligned());

        table.AddRow("Encode", Format.Duration(result.EncodeTime), $"{result.EncodeThroughputMBps:F0} MB/s");
        table.AddRow("Decode", Format.Duration(result.DecodeTime), $"{result.DecodeThroughputMBps:F0} MB/s");
        table.AddRow("[bold]Total[/]", $"[bold]{Format.Duration(result.TotalTime)}[/]", string.Empty);

        AnsiConsole.Write(table);
    }
}
