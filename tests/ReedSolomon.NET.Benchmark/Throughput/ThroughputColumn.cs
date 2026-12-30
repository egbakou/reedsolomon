using System.Globalization;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace ReedSolomon.NET.Benchmark.Throughput;

/// <summary>
/// Shows <see cref="IThroughputScenario.BytesPerOp"/> divided by the mean time.
/// </summary>
public sealed class ThroughputColumn : IColumn
{
    public string Id => nameof(ThroughputColumn);

    public string ColumnName => "Throughput";

    public bool AlwaysShow => true;

    public ColumnCategory Category => ColumnCategory.Custom;

    public int PriorityInCategory => 0;

    public bool IsNumeric => true;

    public UnitType UnitType => UnitType.Dimensionless;

    public string Legend => "Input bytes processed per second (BytesPerOp / Mean).";

    public bool IsAvailable(Summary summary)
        => true;

    public bool IsDefault(Summary summary, BenchmarkCase benchmarkCase)
        => false;

    public string GetValue(Summary summary, BenchmarkCase benchmarkCase)
        => GetValue(summary, benchmarkCase, SummaryStyle.Default);

    public string GetValue(Summary summary, BenchmarkCase benchmarkCase, SummaryStyle style)
    {
        var report = summary[benchmarkCase];
        if (report?.ResultStatistics is null)
        {
            return " - ";
        }

        var bytesPerOp = FindBytesPerOp(benchmarkCase);
        if (bytesPerOp <= 0)
        {
            return " - ";
        }

        const double NanosecondsPerSecond = 1_000_000_000;
        var meanSeconds = report.ResultStatistics.Mean / NanosecondsPerSecond;
        var bytesPerSecond = bytesPerOp / meanSeconds;

        return FormatRate(bytesPerSecond);
    }

    private static long FindBytesPerOp(BenchmarkCase benchmarkCase)
    {
        foreach (var parameter in benchmarkCase.Parameters.Items)
        {
            if (parameter.Value is IThroughputScenario scenario)
            {
                return scenario.BytesPerOp;
            }
        }

        return 0;
    }

    private static string FormatRate(double bytesPerSecond)
    {
        const double BytesPerMebibyte = 1024.0 * 1024.0;
        const double BytesPerGibibyte = BytesPerMebibyte * 1024.0;

        return bytesPerSecond < BytesPerGibibyte
            ? string.Create(CultureInfo.InvariantCulture, $"{bytesPerSecond / BytesPerMebibyte:F0} MiB/s")
            : string.Create(CultureInfo.InvariantCulture, $"{bytesPerSecond / BytesPerGibibyte:F2} GiB/s");
    }
}
