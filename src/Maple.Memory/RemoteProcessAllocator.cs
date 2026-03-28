using Maple.Native;
using Maple.Process;

namespace Maple.Memory;

/// <summary>
/// Adapts raw remote-process memory primitives to the allocator contract used by native layout writers.
/// </summary>
/// <remarks>
/// This allocator enables native object-graph creation in an attached Maple process for APIs that only
/// require allocation, reads, writes, and frees. It does not implement <see cref="INativeRuntimeAllocator"/>;
/// lock-aware runtime substitution still requires execution inside the target process or another runtime
/// mechanism that can participate in native thread ownership.
/// </remarks>
public sealed class RemoteProcessAllocator : INativeAllocator, IDisposable
{
    private readonly IRemoteProcessMemory _processMemory;
    private readonly bool _ownsProcessMemory;
    private bool _disposed;

    /// <summary>
    /// Creates a remote allocator over <paramref name="processMemory"/>.
    /// </summary>
    public RemoteProcessAllocator(IRemoteProcessMemory processMemory, bool ownsProcessMemory = false)
        : this(
            processMemory,
            ownsProcessMemory ? RemoteProcessMemoryOwnership.Owned : RemoteProcessMemoryOwnership.Shared
        ) { }

    /// <summary>
    /// Creates a remote allocator over <paramref name="processMemory"/> with explicit ownership.
    /// </summary>
    public RemoteProcessAllocator(IRemoteProcessMemory processMemory, RemoteProcessMemoryOwnership ownership)
    {
        _processMemory = processMemory ?? throw new ArgumentNullException(nameof(processMemory));
        _ownsProcessMemory = ownership == RemoteProcessMemoryOwnership.Owned;
    }

    /// <summary>
    /// Gets whether this allocator will dispose the underlying process-memory backend.
    /// </summary>
    public bool OwnsProcessMemory => _ownsProcessMemory;

    /// <inheritdoc/>
    public uint Allocate(int size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _processMemory.Allocate(size);
    }

    /// <inheritdoc/>
    public bool Read(uint address, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _processMemory.Read(address, destination);
    }

    /// <inheritdoc/>
    public bool Write(uint address, ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _processMemory.Write(address, data);
    }

    /// <inheritdoc/>
    public void Free(uint address)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _processMemory.Free(address);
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
}
