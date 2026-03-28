using System.Runtime.Versioning;
using Maple.Process;

namespace Maple.Memory;

/// <summary>
/// High-level attached-process facade that owns the raw process session and the first memory-layer helpers.
/// </summary>
/// <remarks>
/// This type intentionally stops at the generic memory boundary: process attachment, raw remote memory access,
/// primitive field reads and writes, and native-layout allocation. Version-specific singleton resolution and
/// client workflow semantics remain in packages such as <c>Maple.Client.V95</c>.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class MemoryWriter : IDisposable
{
    private readonly ProcessHandle _processHandle;
    private readonly WindowsProcessMemory _processMemory;
    private readonly bool _ownsProcessHandle;
    private readonly bool _ownsProcessMemory;
    private bool _disposed;

    /// <summary>
    /// Opens a full memory facade for <paramref name="processId"/>.
    /// </summary>
    public static MemoryWriter Open(int processId, WindowsProcessAccess access = WindowsProcessAccess.Default)
    {
        ProcessHandle processHandle = ProcessHandle.Open(processId, access);

        try
        {
            WindowsProcessMemory processMemory = WindowsProcessMemory.Open(processHandle, access);
            return new MemoryWriter(processHandle, processMemory, ownsProcessHandle: true, ownsProcessMemory: true);
        }
        catch
        {
            processHandle.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Attaches to the first running process whose name matches <paramref name="processName"/> and opens a full memory facade.
    /// </summary>
    public static MemoryWriter Attach(string processName, WindowsProcessAccess access = WindowsProcessAccess.Default)
    {
        ProcessHandle processHandle = ProcessHandle.Attach(processName, access);

        try
        {
            WindowsProcessMemory processMemory = WindowsProcessMemory.Open(processHandle, access);
            return new MemoryWriter(processHandle, processMemory, ownsProcessHandle: true, ownsProcessMemory: true);
        }
        catch
        {
            processHandle.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Creates a memory facade over existing attached-process resources.
    /// </summary>
    public MemoryWriter(
        ProcessHandle processHandle,
        WindowsProcessMemory processMemory,
        bool ownsProcessHandle = false,
        bool ownsProcessMemory = false
    )
    {
        _processHandle = processHandle ?? throw new ArgumentNullException(nameof(processHandle));
        _processMemory = processMemory ?? throw new ArgumentNullException(nameof(processMemory));

        if (_processHandle.ProcessId != _processMemory.ProcessId)
        {
            throw new ArgumentException(
                $"ProcessHandle PID {_processHandle.ProcessId} does not match WindowsProcessMemory PID {_processMemory.ProcessId}.",
                nameof(processMemory)
            );
        }

        _ownsProcessHandle = ownsProcessHandle;
        _ownsProcessMemory = ownsProcessMemory;
        ProcessHandle = _processHandle;
        ProcessMemory = _processMemory;
        MemoryAccessor = new MemoryAccessor(_processMemory, _processMemory, RemoteProcessMemoryOwnership.Shared);
        Allocator = new RemoteProcessAllocator(_processMemory, RemoteProcessMemoryOwnership.Shared);
    }

    /// <summary>
    /// Gets the attached process identifier.
    /// </summary>
    public int ProcessId => _processHandle.ProcessId;

    /// <summary>
    /// Gets the attached process name.
    /// </summary>
    public string ProcessName => _processHandle.ProcessName;

    /// <summary>
    /// Gets whether the underlying process session is still attached.
    /// </summary>
    public bool IsAttached => !_disposed && _processHandle.IsAttached;

    /// <summary>
    /// Gets whether the attached process has exited.
    /// </summary>
    public bool HasExited => _processHandle.HasExited;

    /// <summary>
    /// Gets whether this writer can create remote threads with its current access mask.
    /// </summary>
    public bool CanCreateRemoteThread => !_disposed && (_processHandle.Access & WindowsProcessAccess.CreateThread) != 0;

    /// <summary>
    /// Gets the attached process session.
    /// </summary>
    public ProcessHandle ProcessHandle { get; }

    /// <summary>
    /// Gets the raw attached-process memory backend.
    /// </summary>
    public WindowsProcessMemory ProcessMemory { get; }

    /// <summary>
    /// Gets the primitive read/write accessor.
    /// </summary>
    /// <remarks>
    /// The accessor shares the underlying process memory backend and does not own it independently.
    /// </remarks>
    public MemoryAccessor MemoryAccessor { get; }

    /// <summary>
    /// Gets the native-layout allocator adapter.
    /// </summary>
    /// <remarks>
    /// The allocator shares the underlying process memory backend and does not own it independently.
    /// </remarks>
    public RemoteProcessAllocator Allocator { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;

        Allocator.Dispose();
        MemoryAccessor.Dispose();

        if (_ownsProcessMemory)
            _processMemory.Dispose();

        if (_ownsProcessHandle)
            _processHandle.Dispose();

        _disposed = true;
    }
}
