using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Reports;

namespace ReedSolomon.NET.Benchmark.Throughput;

/// <summary>
/// The configuration of every benchmark class. It has no job on purpose: with one,
/// <c>--job short</c> on the command line would add a second job instead of replacing it.
/// </summary>
public sealed class ThroughputConfig : ManualConfig
{
    public ThroughputConfig()
    {
        AddColumnProvider(DefaultColumnProviders.Instance);
        AddColumn(new ThroughputColumn());
        AddDiagnoser(MemoryDiagnoser.Default);
        WithSummaryStyle(SummaryStyle.Default.WithMaxParameterColumnWidth(80));
        HideColumns("Median");
    }
}
