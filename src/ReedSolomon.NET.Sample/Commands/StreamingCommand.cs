using System.ComponentModel;
using ReedSolomon.NET.Sample.Demos;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Runs the streaming round-trip self-test on a user-supplied file.
/// </summary>
public sealed class StreamingCommand : AsyncCommand<StreamingCommand.Settings>
{
    public sealed class Settings : ShardShapeSettings
    {
        [CommandOption("-s|--source <FILE>")]
        [Description("File to run the self-test on.")]
        public string Source { get; set; } = string.Empty;

        [CommandOption("-w|--work-dir <DIR>")]
        [Description("Where to write shards + the reconstructed file (default: a temp folder).")]
        public string? WorkDirectory { get; set; }

        public override ValidationResult Validate()
            => string.IsNullOrWhiteSpace(Source)
                ? ValidationResult.Error("--source (-s) is required.")
                : base.Validate();
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context,
        Settings settings,
        CancellationToken cancellationToken)
    {
        var workDirectory = settings.WorkDirectory ?? Path.Combine(Path.GetTempPath(), "reedsolomon-shards");

        RoundTripResult result;
        try
        {
            result = await AnsiConsole.Status()
                .StartAsync(
                    "Encoding, dropping shards, reconstructing...",
                    async _ => await StreamingRoundTrip.RunAsync(
                        settings.Source,
                        workDirectory,
                        settings.DataShards,
                        settings.ParityShards,
                        cancellationToken));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            AnsiConsole.MarkupLineInterpolated($"[red]Error:[/] {exception.Message}");

            return 1;
        }

        RoundTripReport.Render(result);

        return result.Recovered ? 0 : 2;
    }
}
