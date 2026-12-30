using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// The <c>-d</c> option of every command that works on an existing shard set.
/// </summary>
public class ShardDirectorySettings : CommandSettings
{
    [CommandOption("-d|--shard-dir <DIR>")]
    [Description("Directory containing the shard.NN files.")]
    public string ShardDirectory { get; set; } = string.Empty;

    public override ValidationResult Validate()
        => string.IsNullOrWhiteSpace(ShardDirectory)
            ? ValidationResult.Error("--shard-dir (-d) is required.")
            : ValidationResult.Success();
}
