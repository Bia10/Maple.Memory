using System.Buffers.Binary;
using Maple.Process;

namespace Maple.Memory.Test;

public sealed class RemoteProcessAllocatorTests
{
    [Test]
    public async Task RemoteProcessAllocator_DelegatesAllocateReadWriteAndFree()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var allocator = new RemoteProcessAllocator(processMemory);

        uint address = allocator.Allocate(4);
        Span<byte> written = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(written, 0x1234_5678u);

        bool writeResult = allocator.Write(address, written);

        Span<byte> readBuffer = stackalloc byte[4];
        bool readResult = allocator.Read(address, readBuffer);
        uint readValue = BinaryPrimitives.ReadUInt32LittleEndian(readBuffer);
        allocator.Free(address);

        await Assert.That(writeResult).IsTrue();
        await Assert.That(readResult).IsTrue();
        await Assert.That(readValue).IsEqualTo(0x1234_5678u);
        await Assert.That(processMemory.AllocateCallCount).IsEqualTo(1);
        await Assert.That(processMemory.WriteCallCount).IsEqualTo(1);
        await Assert.That(processMemory.ReadCallCount).IsEqualTo(1);
        await Assert.That(processMemory.FreeCallCount).IsEqualTo(1);
    }

    [Test]
    public async Task RemoteProcessAllocator_Dispose_WhenOwned_DisposesInnerProcessMemory()
    {
        var processMemory = new FakeRemoteProcessMemory();
        var allocator = new RemoteProcessAllocator(processMemory, ownsProcessMemory: true);

        allocator.Dispose();

        await Assert.That(processMemory.DisposeCallCount).IsEqualTo(1);
    }

    [Test]
    public async Task RemoteProcessAllocator_ExplicitOwnership_ReportsIntent()
    {
        using var sharedProcessMemory = new FakeRemoteProcessMemory();
        using var sharedAllocator = new RemoteProcessAllocator(
            sharedProcessMemory,
            RemoteProcessMemoryOwnership.Shared
        );
        var ownedProcessMemory = new FakeRemoteProcessMemory();
        using var ownedAllocator = new RemoteProcessAllocator(ownedProcessMemory, RemoteProcessMemoryOwnership.Owned);

        await Assert.That(sharedAllocator.OwnsProcessMemory).IsFalse();
        await Assert.That(ownedAllocator.OwnsProcessMemory).IsTrue();
    }

    [Test]
    public async Task RemoteProcessAllocator_Dispose_WhenNotOwned_LeavesInnerProcessMemoryOpen()
    {
        var processMemory = new FakeRemoteProcessMemory();
        var allocator = new RemoteProcessAllocator(processMemory);

        allocator.Dispose();

        await Assert.That(processMemory.DisposeCallCount).IsEqualTo(0);
    }

    [Test]
    public async Task RemoteProcessAllocator_AfterDispose_ThrowsOnUse()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var allocator = new RemoteProcessAllocator(processMemory);
        allocator.Dispose();

        await Assert.That(() => allocator.Allocate(4)).Throws<ObjectDisposedException>();
    }

    private sealed class FakeRemoteProcessMemory : IRemoteProcessMemory, IDisposable
    {
        private readonly Dictionary<uint, byte[]> _allocations = [];
        private uint _nextAddress = 0x1000_0000u;

        public int AllocateCallCount { get; private set; }

        public int ReadCallCount { get; private set; }

        public int WriteCallCount { get; private set; }

        public int FreeCallCount { get; private set; }

        public int DisposeCallCount { get; private set; }

        public uint Allocate(int size)
        {
            AllocateCallCount++;
            uint address = _nextAddress;
            _nextAddress = checked(_nextAddress + (uint)Math.Max(size, 4));
            _allocations.Add(address, new byte[size]);
            return address;
        }

        public bool Read(uint address, Span<byte> destination)
        {
            ReadCallCount++;
            if (!_allocations.TryGetValue(address, out byte[]? bytes) || bytes.Length != destination.Length)
                return false;

            bytes.CopyTo(destination);
            return true;
        }

        public bool Write(uint address, ReadOnlySpan<byte> data)
        {
            WriteCallCount++;
            if (!_allocations.TryGetValue(address, out byte[]? bytes) || bytes.Length != data.Length)
                return false;

            data.CopyTo(bytes);
            return true;
        }

        public void Free(uint address)
        {
            FreeCallCount++;
            _allocations.Remove(address);
        }

        public void Dispose() => DisposeCallCount++;
    }
}
