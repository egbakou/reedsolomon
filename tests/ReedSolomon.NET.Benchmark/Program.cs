// Run everything, which takes hours:
//   dotnet run --project tests/ReedSolomon.NET.Benchmark -c Release
//
// Run one class:
//   dotnet run --project tests/ReedSolomon.NET.Benchmark -c Release -- --filter "*EncodeBenchmarks*"
//
// Run everything with fewer iterations, to see that it works:
//   dotnet run --project tests/ReedSolomon.NET.Benchmark -c Release -- --job short --filter "*"

using BenchmarkDotNet.Running;
using ReedSolomon.NET.Benchmark;

BenchmarkSwitcher.FromAssembly(typeof(EncodeBenchmarks).Assembly)
    .Run(args);
