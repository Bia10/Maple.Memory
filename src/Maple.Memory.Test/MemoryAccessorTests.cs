using System.Buffers.Binary;
using Maple.Native;
using Maple.Process;

namespace Maple.Memory.Test;

public sealed class MemoryAccessorTests
{
    [Test]
    public async Task MemoryAccessor_ReadsPrimitiveValues()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory);

        processMemory.WriteUInt32(0x1000u, 0x1234_5678u);
        processMemory.WriteInt32(0x2000u, -42);
        processMemory.WriteBytes(0x3000u, [0x05]);
        processMemory.WriteInt32(0x4000u, 1);

        await Assert.That(accessor.ReadUInt32(0x1000u)).IsEqualTo(0x1234_5678u);
        await Assert.That(accessor.ReadInt32(0x2000u)).IsEqualTo(-42);
        await Assert.That(accessor.ReadByte(0x3000u)).IsEqualTo((byte)0x05);
        await Assert.That(accessor.ReadBool32(0x4000u)).IsTrue();
    }

    [Test]
    public async Task MemoryAccessor_TryReadUInt32_WhenMissing_ReturnsFalse()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory);

        bool found = accessor.TryReadUInt32(0xDEAD_BEEFu, out uint value);

        await Assert.That(found).IsFalse();
        await Assert.That(value).IsEqualTo(0u);
    }

    [Test]
    public async Task MemoryAccessor_TryReadPointer_ReturnsAliasedUInt32Read()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory);

        processMemory.WriteUInt32(0x5000u, 0x0BAD_F00Du);

        bool found = accessor.TryReadPointer(0x5000u, out uint value);

        await Assert.That(found).IsTrue();
        await Assert.That(value).IsEqualTo(0x0BAD_F00Du);
    }

    [Test]
    public async Task MemoryAccessor_WritesPrimitiveValues()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory);

        accessor.WriteUInt32(0x9000u, 0x1234_5678u);
        accessor.WriteInt32(0x9004u, -7);
        accessor.WriteByte(0x9008u, 0xAB);
        accessor.WriteBool32(0x900Cu, true);
        accessor.WritePointer(0x9010u, 0xCAFE_BABEu);

        await Assert.That(accessor.ReadUInt32(0x9000u)).IsEqualTo(0x1234_5678u);
        await Assert.That(accessor.ReadInt32(0x9004u)).IsEqualTo(-7);
        await Assert.That(accessor.ReadByte(0x9008u)).IsEqualTo((byte)0xAB);
        await Assert.That(accessor.ReadBool32(0x900Cu)).IsTrue();
        await Assert.That(accessor.ReadPointer(0x9010u)).IsEqualTo(0xCAFE_BABEu);
    }

    [Test]
    public async Task MemoryAccessor_Dispose_WhenOwned_DisposesInnerProcessMemory()
    {
        var processMemory = new FakeRemoteProcessMemory();
        var accessor = new MemoryAccessor(processMemory, ownsProcessMemory: true);

        accessor.Dispose();

        await Assert.That(processMemory.DisposeCallCount).IsEqualTo(1);
    }

    [Test]
    public async Task MemoryAccessor_ExplicitOwnership_ReportsIntent()
    {
        using var sharedProcessMemory = new FakeRemoteProcessMemory();
        using var sharedAccessor = new MemoryAccessor(sharedProcessMemory, RemoteProcessMemoryOwnership.Shared);
        var ownedProcessMemory = new FakeRemoteProcessMemory();
        using var ownedAccessor = new MemoryAccessor(ownedProcessMemory, RemoteProcessMemoryOwnership.Owned);

        await Assert.That(sharedAccessor.OwnsProcessMemory).IsFalse();
        await Assert.That(ownedAccessor.OwnsProcessMemory).IsTrue();
    }

    [Test]
    public async Task MemoryAccessor_InspectionSupport_IsExplicit()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessorWithoutInspector = new MemoryAccessor(processMemory);
        using var accessorWithInspector = new MemoryAccessor(
            processMemory,
            processMemory,
            RemoteProcessMemoryOwnership.Shared
        );

        await Assert.That(accessorWithoutInspector.SupportsRegionInspection).IsFalse();
        await Assert.That(accessorWithInspector.SupportsRegionInspection).IsTrue();
    }

    [Test]
    public async Task MemoryAccessor_TryQuery_WhenBackendSupportsInspector_ReturnsRegion()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory, processMemory, RemoteProcessMemoryOwnership.Shared);
        processMemory.AddRegion(0x1000u, 0x100u, WindowsMemoryProtection.ReadWrite);

        bool found = accessor.TryQuery(0x1080u, out ProcessMemoryRegion region);

        await Assert.That(found).IsTrue();
        await Assert.That(region.Contains(0x1080u)).IsTrue();
        await Assert.That(region.RegionSize).IsEqualTo((nuint)0x100);
    }

    [Test]
    public async Task MemoryAccessor_CanReadRange_WhenRegionReadable_ReturnsTrue()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory, processMemory, RemoteProcessMemoryOwnership.Shared);
        processMemory.AddRegion(0x1000u, 0x80u, WindowsMemoryProtection.ExecuteRead);

        bool readable = accessor.CanReadRange(0x1010u, 0x20);

        await Assert.That(readable).IsTrue();
    }

    [Test]
    public async Task MemoryAccessor_CanWriteRange_WhenRegionReadOnly_ReturnsFalse()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory, processMemory, RemoteProcessMemoryOwnership.Shared);
        processMemory.AddRegion(0x1000u, 0x80u, WindowsMemoryProtection.ReadOnly);

        bool writable = accessor.CanWriteRange(0x1010u, 0x20);

        await Assert.That(writable).IsFalse();
    }

    [Test]
    public async Task MemoryAccessor_TryReadStable_WhenSnapshotSettles_ReturnsTrue()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory, processMemory, RemoteProcessMemoryOwnership.Shared);
        processMemory.AddRegion(0x2000u, 0x20u, WindowsMemoryProtection.ReadWrite);
        processMemory.QueueReadSequence(0x2000u, [0x01, 0x00], [0x02, 0x00], [0x02, 0x00]);

        Span<byte> destination = stackalloc byte[2];
        bool stable = accessor.TryReadStable(0x2000u, destination, maxAttempts: 3);
        byte first = destination[0];
        byte second = destination[1];

        await Assert.That(stable).IsTrue();
        await Assert.That(first).IsEqualTo((byte)0x02);
        await Assert.That(second).IsEqualTo((byte)0x00);
    }

    [Test]
    public async Task MemoryAccessor_TryReadStable_WhenSnapshotNeverSettles_ReturnsFalse()
    {
        using var processMemory = new FakeRemoteProcessMemory();
        using var accessor = new MemoryAccessor(processMemory, processMemory, RemoteProcessMemoryOwnership.Shared);
        processMemory.AddRegion(0x2000u, 0x20u, WindowsMemoryProtection.ReadWrite);
        processMemory.QueueReadSequence(0x2000u, [0x01], [0x02], [0x03]);

        Span<byte> destination = stackalloc byte[1];
        bool stable = accessor.TryReadStable(0x2000u, destination, maxAttempts: 3);
        byte value = destination[0];

        await Assert.That(stable).IsFalse();
        await Assert.That(value).IsEqualTo((byte)0x03);
    }

    private sealed class FakeRemoteProcessMemory : IRemoteProcessMemory, IRemoteProcessMemoryInspector
    {
        private readonly Dictionary<uint, byte[]> _values = [];
        private readonly List<ProcessMemoryRegion> _regions = [];
        private readonly Dictionary<uint, Queue<byte[]>> _readSequences = [];

        public int DisposeCallCount { get; private set; }

        public uint Allocate(int size) => throw new NotSupportedException();

        public bool Read(uint address, Span<byte> destination)
        {
            if (_readSequences.TryGetValue(address, out Queue<byte[]>? sequence) && sequence.Count > 0)
            {
                byte[] next = sequence.Dequeue();
                if (next.Length != destination.Length)
                    return false;

                next.CopyTo(destination);
                return true;
            }

            foreach ((uint baseAddress, byte[] bytes) in _values)
            {
                uint endAddress = baseAddress + (uint)bytes.Length;
                uint requestedEnd = address + (uint)destination.Length;
                if (address < baseAddress || requestedEnd > endAddress)
                    continue;

                bytes.AsSpan((int)(address - baseAddress), destination.Length).CopyTo(destination);
                return true;
            }

            return false;
        }

        public bool Write(uint address, ReadOnlySpan<byte> data)
        {
            _values[address] = data.ToArray();
            return true;
        }

        public void Free(uint address) => _values.Remove(address);

        public void Dispose() => DisposeCallCount++;

        public bool TryQuery(nuint address, out ProcessMemoryRegion region)
        {
            foreach (ProcessMemoryRegion candidate in _regions)
            {
                if (candidate.Contains(address))
                {
                    region = candidate;
                    return true;
                }
            }

            region = default;
            return false;
        }

        public void AddRegion(
            uint baseAddress,
            uint regionSize,
            WindowsMemoryProtection protect,
            WindowsMemoryState state = WindowsMemoryState.Commit,
            WindowsMemoryType type = WindowsMemoryType.Private
        ) => _regions.Add(new ProcessMemoryRegion(baseAddress, baseAddress, protect, regionSize, state, protect, type));

        public void QueueReadSequence(uint address, params byte[][] values) =>
            _readSequences[address] = new Queue<byte[]>(values);

        public void WriteBytes(uint address, ReadOnlySpan<byte> data) => _values[address] = data.ToArray();

        public void WriteUInt32(uint address, uint value)
        {
            byte[] bytes = new byte[TypeSizes.UInt32];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            _values[address] = bytes;
        }

        public void WriteInt32(uint address, int value)
        {
            byte[] bytes = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            _values[address] = bytes;
        }
    }
}
