using ReedSolomon.NET.Sample.Workflows;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Rebuilds the missing and corrupt shards of a set, so that it can survive new losses.
/// </summary>
public sealed class RepairCommand : AsyncCommand<ShardDirectorySettings>
{
    public override async Task<int> ExecuteAsync(
        CommandContext context,
        ShardDirectorySettings settings,
        CancellationToken cancellationToken)
    {
        int[] repaired;
        try
        {
            repaired = await AnsiConsole.Status()
                .StartAsync(
                    "Checking every chunk + rebuilding the damaged shards...",
                    async _ => await FileRepairer.RepairAsync(settings.ShardDirectory, cancellationToken));
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or InvalidDataException
            or InvalidOperationException)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Cannot repair:[/] {exception.Message}");

            return 1;
        }

        var message = repaired.Length == 0
            ? "Every shard is good, nothing to repair."
            : $"Rebuilt shard(s) {string.Join(", ", repaired)}.";
        AnsiConsole.MarkupLineInterpolated($"[green]PASS[/] {message}");

        return 0;
    }
}
