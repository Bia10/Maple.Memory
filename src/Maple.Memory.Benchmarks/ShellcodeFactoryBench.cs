using BenchmarkDotNet.Attributes;
using Maple.Memory.Execution;

namespace Maple.Memory.Benchmarks;

public class ShellcodeFactoryBench
{
    private readonly uint[] _arguments = [1u, 2u, 3u, 4u];

    [Benchmark]
    public byte[] CreateStdCallStub() => ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, _arguments);

    [Benchmark]
    public byte[] CreateCdeclStub() =>
        ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, _arguments, X86CallingConvention.Cdecl);

    [Benchmark]
    public byte[] CreateThisCallStub() =>
        ShellcodeFactory.CreateThreadProcCallStub(
            0x1234_5678u,
            _arguments,
            X86CallingConvention.ThisCall,
            0xDEAD_BEEFu
        );
}
