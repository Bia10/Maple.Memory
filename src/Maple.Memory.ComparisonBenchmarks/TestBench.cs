using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Maple.Memory.Execution;

namespace Maple.Memory.ComparisonBenchmarks;

[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams)]
[BenchmarkCategory("0")]
public class TestBench
{
    private readonly uint[] _arguments = [1u, 2u, 3u, 4u];

    [Params(25_000)]
    public int Count { get; set; }

    [Benchmark(Baseline = true)]
    public byte[] MapleMemory______()
    {
        return ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, _arguments);
    }
}
