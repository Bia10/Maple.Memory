using System.Runtime.Versioning;
using Maple.Process;

namespace Maple.Memory.Execution.Test;

[SupportedOSPlatform("windows")]
public sealed class RemoteFunctionCallerTests
{
    [Test]
    public async Task Call_StdCall_WritesStubStartsThreadAndReturnsExitCode()
    {
        using var backend = new FakeRemoteFunctionExecutionBackend(exitCode: 0x1234_5678u);
        var caller = new RemoteFunctionCaller(backend);

        uint result = caller.CallStd(0x00AB_CDEFu, [1u, 2u]);
        byte[] expectedStub = ShellcodeFactory.CreateThreadProcCallStub(0x00AB_CDEFu, [1u, 2u]);

        await Assert.That(result).IsEqualTo(0x1234_5678u);
        await Assert.That(backend.AllocateSize).IsEqualTo(expectedStub.Length);
        await Assert.That(backend.LastWriteAddress).IsEqualTo(backend.AllocatedAddress);
        await Assert.That(backend.LastWriteBytes.AsSpan().SequenceEqual(expectedStub)).IsTrue();
        await Assert.That(backend.PreparedAddress).IsEqualTo(backend.AllocatedAddress);
        await Assert.That(backend.PreparedSize).IsEqualTo(expectedStub.Length);
        await Assert.That(backend.ThreadStartAddress).IsEqualTo(backend.AllocatedAddress);
        await Assert.That(backend.FreeAddress).IsEqualTo(backend.AllocatedAddress);
    }

    [Test]
    public async Task MemoryWriterExecutionBackend_WhenWriterLacksCreateThreadAccess_Throws()
    {
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var writer = MemoryWriter.Open(currentProcess.Id, WindowsProcessAccess.Default);

        await Assert.That(() => new MemoryWriterExecutionBackend(writer)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Call_WhenStubWriteFails_FreesAllocationAndThrows()
    {
        using var backend = new FakeRemoteFunctionExecutionBackend(exitCode: 0, writeResult: false);
        var caller = new RemoteFunctionCaller(backend);

        await Assert.That(() => caller.CallStd(0x00AB_CDEFu, [])).Throws<InvalidOperationException>();
        await Assert.That(backend.FreeAddress).IsEqualTo(backend.AllocatedAddress);
        await Assert.That(backend.ThreadCreated).IsFalse();
    }

    [Test]
    public async Task Call_WhenThreadCreationFails_FreesAllocationAndRethrows()
    {
        using var backend = new FakeRemoteFunctionExecutionBackend(
            exitCode: 0,
            threadException: new InvalidOperationException("boom")
        );
        var caller = new RemoteFunctionCaller(backend);

        await Assert.That(() => caller.CallStd(0x00AB_CDEFu, [])).Throws<InvalidOperationException>();
        await Assert.That(backend.FreeAddress).IsEqualTo(backend.AllocatedAddress);
        await Assert.That(backend.ThreadCreated).IsTrue();
    }

    [Test]
    public async Task CallThis_UsesThisCallStubShape()
    {
        using var backend = new FakeRemoteFunctionExecutionBackend(exitCode: 7u);
        var caller = new RemoteFunctionCaller(backend);

        _ = caller.CallThis(0x00AB_CDEFu, 0x1111_2222u, [0x3333_4444u]);
        byte[] expectedStub = ShellcodeFactory.CreateThreadProcCallStub(
            0x00AB_CDEFu,
            [0x3333_4444u],
            X86CallingConvention.ThisCall,
            0x1111_2222u
        );

        await Assert.That(backend.LastWriteBytes.AsSpan().SequenceEqual(expectedStub)).IsTrue();
    }

    private sealed class FakeRemoteFunctionExecutionBackend : IRemoteFunctionExecutionBackend, IDisposable
    {
        private readonly uint _exitCode;
        private readonly bool _writeResult;
        private readonly Exception? _threadException;

        public FakeRemoteFunctionExecutionBackend(
            uint exitCode,
            bool writeResult = true,
            Exception? threadException = null
        )
        {
            _exitCode = exitCode;
            _writeResult = writeResult;
            _threadException = threadException;
        }

        public uint AllocatedAddress { get; } = 0x5000u;

        public int AllocateSize { get; private set; }

        public uint LastWriteAddress { get; private set; }

        public byte[] LastWriteBytes { get; private set; } = [];

        public uint ThreadStartAddress { get; private set; }

        public uint PreparedAddress { get; private set; }

        public int PreparedSize { get; private set; }

        public uint FreeAddress { get; private set; }

        public bool ThreadCreated { get; private set; }

        public uint Allocate(int size)
        {
            AllocateSize = size;
            return AllocatedAddress;
        }

        public bool Write(uint address, ReadOnlySpan<byte> data)
        {
            LastWriteAddress = address;
            LastWriteBytes = data.ToArray();
            return _writeResult;
        }

        public void Free(uint address) => FreeAddress = address;

        public void PrepareForExecution(uint address, int size)
        {
            PreparedAddress = address;
            PreparedSize = size;
        }

        public IRemoteCallThread CreateThread(uint startAddress)
        {
            ThreadCreated = true;
            ThreadStartAddress = startAddress;

            if (_threadException is not null)
                throw _threadException;

            return new FakeRemoteCallThread(_exitCode);
        }

        public void Dispose() { }
    }

    private sealed class FakeRemoteCallThread(uint exitCode) : IRemoteCallThread
    {
        public uint ThreadId => 1u;

        public bool Wait() => true;

        public uint GetExitCode() => exitCode;

        public void Dispose() { }
    }
}
