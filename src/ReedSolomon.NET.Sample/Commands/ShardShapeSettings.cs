using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace ReedSolomon.NET.Sample.Commands;

/// <summary>
/// The <c>-k/-m</c> options of every command that creates a shard set.
/// </summary>
public abstract class ShardShapeSettings : CommandSettings
{
    private const int DefaultDataShards = 10;
    private const int DefaultParityShards = 4;
    private const int MaxTotalShards = 256; // GF(2^8) ceiling

    [CommandOption("-k|--data <N>")]
    [Description("Number of data shards (K).")]
    [DefaultValue(DefaultDataShards)]
    public int DataShards { get; set; }

    [CommandOption("-m|--parity <N>")]
    [Description("Number of parity shards (M) - how many shard losses survive.")]
    [DefaultValue(DefaultParityShards)]
    public int ParityShards { get; set; }

    public override ValidationResult Validate()
    {
        if (DataShards < 1 || ParityShards < 1)
        {
            return ValidationResult.Error("--data (-k) and --parity (-m) must both be at least 1.");
        }

        return DataShards + ParityShards > MaxTotalShards
            ? ValidationResult.Error($"K + M must not exceed {MaxTotalShards} (GF(2^8) limit).")
            : ValidationResult.Success();
    }
}
