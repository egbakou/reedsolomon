using System.ComponentModel;
using ReedSolomon.NET.Sample.Demos;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// Generates a random file, then runs the streaming round-trip self-test on it.
/// </summary>
public sealed class DemoCommand : AsyncCommand<DemoCommand.Settings>
{
    public sealed class Settings : ShardShapeSettings
    {
        [CommandArgument(0, "[size-mb]")]
        [Description("Random test file size in MB (default 64).")]
        [DefaultValue(64)]
        public int SizeMb { get; set; }

        public override ValidationResult Validate()
            => SizeMb < 1 ? ValidationResult.Error("The size must be at least 1 MB.") : base.Validate();
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context,
        Settings settings,
        CancellationToken cancellationToken)
    {
        var workDirectory = Path.Combine(Path.GetTempPath(), "reedsolomon-demo");
        Directory.CreateDirectory(workDirectory);

        var sourcePath = Path.Combine(workDirectory, $"random-{settings.SizeMb}MB.bin");

        const long BytesPerMegabyte = 1024 * 1024;
        var length = settings.SizeMb * BytesPerMegabyte;

        RoundTripResult result;
        try
        {
            await AnsiConsole.Status()
                .StartAsync(
                    $"Generating {settings.SizeMb} MB random file...",
                    async _ => await StreamingRoundTrip.GenerateRandomFileAsync(sourcePath, length, cancellationToken));

            result = await AnsiConsole.Status()
                .StartAsync(
                    "Encoding, dropping shards, reconstructing...",
                    async _ => await StreamingRoundTrip.RunAsync(
                        sourcePath,
                        workDirectory,
                        settings.DataShards,
                        settings.ParityShards,
                        cancellationToken));
        }
        finally
        {
            TryDelete(sourcePath);
        }

        RoundTripReport.Render(result);

        return result.Recovered ? 0 : 2;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // The file is in the temporary folder, so it may stay.
        }
    }
}
