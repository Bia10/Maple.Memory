using System.Buffers;
using System.Buffers.Binary;
using Maple.Native;

namespace Maple.Memory;

/// <summary>
/// Primitive read/write facade over an attached Maple process memory backend.
/// </summary>
/// <remarks>
/// This layer intentionally stays close to raw x86 process-memory semantics: fixed-width reads and writes,
/// pointer reads, and simple boolean decoding. Higher-level client-specific interpretation belongs
/// in versioned packages such as <c>Maple.Client.V95</c>.
/// </remarks>
public sealed class MemoryAccessor : IDisposable
{
    private const int StackStringBytes = 256;

    private readonly Process.IRemoteProcessMemory _processMemory;
    private readonly Process.IRemoteProcessMemoryInspector? _processMemoryInspector;
    private readonly bool _ownsProcessMemory;
    private bool _disposed;

    /// <summary>
    /// Creates a read accessor over <paramref name="processMemory"/>.
    /// </summary>
    public MemoryAccessor(Process.IRemoteProcessMemory processMemory, bool ownsProcessMemory = false)
        : this(
            processMemory,
            processMemoryInspector: null,
            ownsProcessMemory ? RemoteProcessMemoryOwnership.Owned : RemoteProcessMemoryOwnership.Shared
        ) { }

    /// <summary>
    /// Creates a read accessor over <paramref name="processMemory"/> with explicit region-inspection support.
    /// </summary>
    public MemoryAccessor(
        Process.IRemoteProcessMemory processMemory,
        Process.IRemoteProcessMemoryInspector processMemoryInspector,
        bool ownsProcessMemory = false
    )
        : this(
            processMemory,
            processMemoryInspector,
            ownsProcessMemory ? RemoteProcessMemoryOwnership.Owned : RemoteProcessMemoryOwnership.Shared
        ) { }

    /// <summary>
    /// Creates a read accessor over <paramref name="processMemory"/> with explicit ownership.
    /// </summary>
    public MemoryAccessor(Process.IRemoteProcessMemory processMemory, RemoteProcessMemoryOwnership ownership)
        : this(processMemory, processMemoryInspector: null, ownership) { }

    /// <summary>
    /// Creates a read accessor over <paramref name="processMemory"/> with explicit inspection support and ownership.
    /// </summary>
    public MemoryAccessor(
        Process.IRemoteProcessMemory processMemory,
        Process.IRemoteProcessMemoryInspector? processMemoryInspector,
        RemoteProcessMemoryOwnership ownership
    )
    {
        _processMemory = processMemory ?? throw new ArgumentNullException(nameof(processMemory));
        _processMemoryInspector = processMemoryInspector;
        _ownsProcessMemory = ownership == RemoteProcessMemoryOwnership.Owned;
    }

    /// <summary>
    /// Gets whether this accessor will dispose the underlying process-memory backend.
    /// </summary>
    public bool OwnsProcessMemory => _ownsProcessMemory;

    /// <summary>
    /// Gets whether this accessor has an explicit region-inspection backend.
    /// </summary>
    public bool SupportsRegionInspection => _processMemoryInspector is not null;

    /// <summary>
    /// Reads bytes from <paramref name="address"/> into <paramref name="destination"/>.
    /// </summary>
    public bool Read(uint address, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _processMemory.Read(address, destination);
    }

    /// <summary>
    /// Writes bytes to <paramref name="address"/> from <paramref name="source"/>.
    /// </summary>
    public bool Write(uint address, ReadOnlySpan<byte> source)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _processMemory.Write(address, source);
    }

    /// <summary>
    /// Attempts to query the virtual-memory region containing <paramref name="address"/>.
    /// </summary>
    public bool TryQuery(uint address, out Process.ProcessMemoryRegion region)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_processMemoryInspector is null)
        {
            region = default;
            return false;
        }

        return _processMemoryInspector.TryQuery(address, out region);
    }

    /// <summary>
    /// Gets whether the requested range is readable according to region metadata when the backend supports it.
    /// </summary>
    public bool CanReadRange(uint address, int byteCount)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (byteCount < 0)
            throw new ArgumentOutOfRangeException(nameof(byteCount));

        if (byteCount == 0)
            return true;

        return CanAccessRange(address, byteCount, IsReadable);
    }

    /// <summary>
    /// Gets whether the requested range is writable according to region metadata when the backend supports it.
    /// </summary>
    public bool CanWriteRange(uint address, int byteCount)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (byteCount < 0)
            throw new ArgumentOutOfRangeException(nameof(byteCount));

        if (byteCount == 0)
            return true;

        return CanAccessRange(address, byteCount, IsWritable);
    }

    /// <summary>
    /// Attempts to read a byte range until two consecutive reads match or the retry budget is exhausted.
    /// </summary>
    public bool TryReadStable(uint address, Span<byte> destination, int maxAttempts = 3)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (maxAttempts <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));

        if (destination.IsEmpty)
            return true;

        if (_processMemoryInspector is not null && !CanReadRange(address, destination.Length))
            return false;

        if (!_processMemory.Read(address, destination))
            return false;

        if (maxAttempts == 1)
            return true;

        if (destination.Length <= StackStringBytes)
        {
            Span<byte> scratch = stackalloc byte[StackStringBytes];
            return TryReadStableCore(address, destination, scratch[..destination.Length], maxAttempts - 1);
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(destination.Length);
        try
        {
            return TryReadStableCore(address, destination, rented.AsSpan(0, destination.Length), maxAttempts - 1);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented, clearArray: true);
        }
    }

    /// <summary>
    /// Reads a byte range until two consecutive reads match or throws when stability cannot be proven.
    /// </summary>
    public void ReadStable(uint address, Span<byte> destination, int maxAttempts = 3)
    {
        if (!TryReadStable(address, destination, maxAttempts))
        {
            throw new InvalidOperationException(
                $"Failed to read a stable {destination.Length} byte snapshot from 0x{address:X8} within {maxAttempts} attempt(s)."
            );
        }
    }

    /// <summary>
    /// Attempts to read an 8-bit unsigned value.
    /// </summary>
    public bool TryReadByte(uint address, out byte value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(byte)];
        if (!Read(address, bytes))
        {
            value = 0;
            return false;
        }

        value = bytes[0];
        return true;
    }

    /// <summary>
    /// Reads an 8-bit unsigned value or throws if the read fails.
    /// </summary>
    public byte ReadByte(uint address)
    {
        if (!TryReadByte(address, out byte value))
            throw CreateReadException(address, sizeof(byte));

        return value;
    }

    /// <summary>
    /// Attempts to write an 8-bit unsigned value.
    /// </summary>
    public bool TryWriteByte(uint address, byte value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(byte)];
        bytes[0] = value;
        return Write(address, bytes);
    }

    /// <summary>
    /// Writes an 8-bit unsigned value or throws if the write fails.
    /// </summary>
    public void WriteByte(uint address, byte value)
    {
        if (!TryWriteByte(address, value))
            throw CreateWriteException(address, sizeof(byte));
    }

    /// <summary>
    /// Attempts to read a 32-bit signed integer.
    /// </summary>
    public bool TryReadInt32(uint address, out int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        if (!Read(address, bytes))
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        return true;
    }

    /// <summary>
    /// Reads a 32-bit signed integer or throws if the read fails.
    /// </summary>
    public int ReadInt32(uint address)
    {
        if (!TryReadInt32(address, out int value))
            throw CreateReadException(address, sizeof(int));

        return value;
    }

    /// <summary>
    /// Attempts to write a 32-bit signed integer.
    /// </summary>
    public bool TryWriteInt32(uint address, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return Write(address, bytes);
    }

    /// <summary>
    /// Writes a 32-bit signed integer or throws if the write fails.
    /// </summary>
    public void WriteInt32(uint address, int value)
    {
        if (!TryWriteInt32(address, value))
            throw CreateWriteException(address, sizeof(int));
    }

    /// <summary>
    /// Attempts to read a 32-bit unsigned integer.
    /// </summary>
    public bool TryReadUInt32(uint address, out uint value)
    {
        Span<byte> bytes = stackalloc byte[TypeSizes.UInt32];
        if (!Read(address, bytes))
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return true;
    }

    /// <summary>
    /// Reads a 32-bit unsigned integer or throws if the read fails.
    /// </summary>
    public uint ReadUInt32(uint address)
    {
        if (!TryReadUInt32(address, out uint value))
            throw CreateReadException(address, TypeSizes.UInt32);

        return value;
    }

    /// <summary>
    /// Attempts to write a 32-bit unsigned integer.
    /// </summary>
    public bool TryWriteUInt32(uint address, uint value)
    {
        Span<byte> bytes = stackalloc byte[TypeSizes.UInt32];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return Write(address, bytes);
    }

    /// <summary>
    /// Writes a 32-bit unsigned integer or throws if the write fails.
    /// </summary>
    public void WriteUInt32(uint address, uint value)
    {
        if (!TryWriteUInt32(address, value))
            throw CreateWriteException(address, TypeSizes.UInt32);
    }

    /// <summary>
    /// Reads a 32-bit x86 pointer value.
    /// </summary>
    public uint ReadPointer(uint address) => ReadUInt32(address);

    /// <summary>
    /// Writes a 32-bit x86 pointer value.
    /// </summary>
    public void WritePointer(uint address, uint value) => WriteUInt32(address, value);

    /// <summary>
    /// Attempts to read a 32-bit x86 pointer value.
    /// </summary>
    public bool TryReadPointer(uint address, out uint value) => TryReadUInt32(address, out value);

    /// <summary>
    /// Attempts to write a 32-bit x86 pointer value.
    /// </summary>
    public bool TryWritePointer(uint address, uint value) => TryWriteUInt32(address, value);

    /// <summary>
    /// Attempts to read a Win32-style boolean stored as a 32-bit integer.
    /// </summary>
    public bool TryReadBool32(uint address, out bool value)
    {
        if (!TryReadInt32(address, out int rawValue))
        {
            value = false;
            return false;
        }

        value = rawValue != 0;
        return true;
    }

    /// <summary>
    /// Reads a Win32-style boolean stored as a 32-bit integer.
    /// </summary>
    public bool ReadBool32(uint address)
    {
        if (!TryReadBool32(address, out bool value))
            throw CreateReadException(address, sizeof(int));

        return value;
    }

    /// <summary>
    /// Attempts to write a Win32-style boolean as a 32-bit integer.
    /// </summary>
    public bool TryWriteBool32(uint address, bool value) => TryWriteInt32(address, value ? 1 : 0);

    /// <summary>
    /// Writes a Win32-style boolean as a 32-bit integer.
    /// </summary>
    public void WriteBool32(uint address, bool value)
    {
        if (!TryWriteBool32(address, value))
            throw CreateWriteException(address, sizeof(int));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;

        if (_ownsProcessMemory)
            _processMemory.Dispose();

        _disposed = true;
    }

    private static InvalidOperationException CreateReadException(uint address, int size) =>
        new($"Failed to read {size} byte(s) from 0x{address:X8}.");

    private static InvalidOperationException CreateWriteException(uint address, int size) =>
        new($"Failed to write {size} byte(s) to 0x{address:X8}.");

    private bool CanAccessRange(uint address, int byteCount, Func<Process.ProcessMemoryRegion, bool> predicate)
    {
        if (_processMemoryInspector is null)
            return false;

        nuint currentAddress = address;
        nuint remaining = (nuint)byteCount;

        while (remaining > 0)
        {
            if (!_processMemoryInspector.TryQuery(currentAddress, out Process.ProcessMemoryRegion region))
                return false;

            if (!predicate(region) || !region.Contains(currentAddress))
                return false;

            nuint consumed = currentAddress - region.BaseAddress;
            if (consumed >= region.RegionSize)
                return false;

            nuint available = region.RegionSize - consumed;
            if (available >= remaining)
                return true;

            currentAddress += available;
            remaining -= available;
        }

        return true;
    }

    private bool TryReadStableCore(uint address, Span<byte> destination, Span<byte> scratch, int remainingAttempts)
    {
        for (int attempt = 0; attempt < remainingAttempts; attempt++)
        {
            if (!_processMemory.Read(address, scratch))
                return false;

            if (scratch.SequenceEqual(destination))
                return true;

            scratch.CopyTo(destination);
        }

        return false;
    }

    private static bool IsReadable(Process.ProcessMemoryRegion region)
    {
        if (region.State != Process.WindowsMemoryState.Commit)
            return false;

        Process.WindowsMemoryProtection protect = region.Protect;
        if ((protect & Process.WindowsMemoryProtection.Guard) != 0)
            return false;

        return protect switch
        {
            Process.WindowsMemoryProtection.ReadOnly
            or Process.WindowsMemoryProtection.ReadWrite
            or Process.WindowsMemoryProtection.WriteCopy
            or Process.WindowsMemoryProtection.ExecuteRead
            or Process.WindowsMemoryProtection.ExecuteReadWrite
            or Process.WindowsMemoryProtection.ExecuteWriteCopy => true,
            _ => false,
        };
    }

    private static bool IsWritable(Process.ProcessMemoryRegion region)
    {
        if (region.State != Process.WindowsMemoryState.Commit)
            return false;

        Process.WindowsMemoryProtection protect = region.Protect;
        if ((protect & Process.WindowsMemoryProtection.Guard) != 0)
            return false;

        return protect switch
        {
            Process.WindowsMemoryProtection.ReadWrite
            or Process.WindowsMemoryProtection.WriteCopy
            or Process.WindowsMemoryProtection.ExecuteReadWrite
            or Process.WindowsMemoryProtection.ExecuteWriteCopy => true,
            _ => false,
        };
    }
}
