using System.Runtime.Versioning;
using Maple.Process;

namespace Maple.Memory.Execution;

/// <summary>
/// Executes x86 functions in an attached remote process by allocating one temporary thread-proc call stub.
/// </summary>
/// <remarks>
/// This first slice intentionally stays narrow: build the shellcode with <see cref="ShellcodeFactory"/>,
/// write it into the target process, start one remote thread at the stub address, wait for completion,
/// capture the thread exit code, and release the temporary stub allocation.
/// </remarks>
public sealed class RemoteFunctionCaller
{
    private readonly IRemoteFunctionExecutionBackend _backend;

    /// <summary>
    /// Creates a remote function caller over a caller-supplied execution backend.
    /// </summary>
    public RemoteFunctionCaller(IRemoteFunctionExecutionBackend backend) =>
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));

    /// <summary>
    /// Invokes <paramref name="functionAddress"/> using the supplied x86 calling convention and returns the 32-bit result.
    /// </summary>
    public uint Call(
        uint functionAddress,
        ReadOnlySpan<uint> arguments,
        X86CallingConvention callingConvention = X86CallingConvention.StdCall,
        uint? thisPointer = null
    )
    {
        byte[] stub = ShellcodeFactory.CreateThreadProcCallStub(
            functionAddress,
            arguments,
            callingConvention,
            thisPointer
        );
        uint stubAddress = _backend.Allocate(stub.Length);

        try
        {
            if (!_backend.Write(stubAddress, stub))
            {
                throw new InvalidOperationException($"Failed to write the remote call stub to 0x{stubAddress:X8}.");
            }

            _backend.PrepareForExecution(stubAddress, stub.Length);

            using IRemoteCallThread thread = _backend.CreateThread(stubAddress);
            if (!thread.Wait())
                throw new TimeoutException("Remote function thread wait unexpectedly timed out.");

            return thread.GetExitCode();
        }
        finally
        {
            _backend.Free(stubAddress);
        }
    }

    /// <summary>
    /// Invokes a <c>__thiscall</c> function with <paramref name="thisPointer"/> in <c>ECX</c>.
    /// </summary>
    public uint CallThis(uint functionAddress, uint thisPointer, ReadOnlySpan<uint> arguments) =>
        Call(functionAddress, arguments, X86CallingConvention.ThisCall, thisPointer);

    /// <summary>
    /// Invokes a <c>__stdcall</c> function.
    /// </summary>
    public uint CallStd(uint functionAddress, ReadOnlySpan<uint> arguments) =>
        Call(functionAddress, arguments, X86CallingConvention.StdCall);

    /// <summary>
    /// Invokes a <c>__cdecl</c> function.
    /// </summary>
    public uint CallCdecl(uint functionAddress, ReadOnlySpan<uint> arguments) =>
        Call(functionAddress, arguments, X86CallingConvention.Cdecl);
}

/// <summary>
/// Backend contract for one remote x86 function invocation strategy.
/// </summary>
public interface IRemoteFunctionExecutionBackend
{
    /// <summary>
    /// Allocates one writable stub buffer in the target address space.
    /// </summary>
    uint Allocate(int size);

    /// <summary>
    /// Writes one stub buffer to the target address space.
    /// </summary>
    bool Write(uint address, ReadOnlySpan<byte> data);

    /// <summary>
    /// Releases one previously allocated stub buffer.
    /// </summary>
    void Free(uint address);

    /// <summary>
    /// Finalises one written stub buffer so the target process can execute it safely.
    /// </summary>
    void PrepareForExecution(uint address, int size);

    /// <summary>
    /// Starts one thread at the supplied stub address.
    /// </summary>
    IRemoteCallThread CreateThread(uint startAddress);
}

/// <summary>
/// Represents one remote thread used to execute a generated call stub.
/// </summary>
public interface IRemoteCallThread : IDisposable
{
    /// <summary>
    /// Gets the native thread identifier.
    /// </summary>
    uint ThreadId { get; }

    /// <summary>
    /// Waits for the remote thread to complete.
    /// </summary>
    bool Wait();

    /// <summary>
    /// Gets the remote thread exit code.
    /// </summary>
    uint GetExitCode();
}

[SupportedOSPlatform("windows")]
public sealed class MemoryWriterExecutionBackend : IRemoteFunctionExecutionBackend
{
    private readonly MemoryWriter _memoryWriter;

    public MemoryWriterExecutionBackend(MemoryWriter memoryWriter)
    {
        ArgumentNullException.ThrowIfNull(memoryWriter);

        if (!memoryWriter.CanCreateRemoteThread)
        {
            throw new ArgumentException(
                $"{nameof(memoryWriter)} must be opened with {nameof(WindowsProcessAccess)}.{nameof(WindowsProcessAccess.RemoteExecution)} or another access mask that includes {nameof(WindowsProcessAccess.CreateThread)}.",
                nameof(memoryWriter)
            );
        }

        _memoryWriter = memoryWriter;
    }

    public uint Allocate(int size) => _memoryWriter.Allocator.Allocate(size);

    public bool Write(uint address, ReadOnlySpan<byte> data) => _memoryWriter.MemoryAccessor.Write(address, data);

    public void Free(uint address) => _memoryWriter.Allocator.Free(address);

    public void PrepareForExecution(uint address, int size) =>
        _memoryWriter.ProcessMemory.Protect(address, size, WindowsMemoryProtection.ExecuteRead);

    public IRemoteCallThread CreateThread(uint startAddress) =>
        new WindowsRemoteCallThread(_memoryWriter.ProcessMemory.CreateRemoteThread((nint)startAddress));
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsRemoteCallThread : IRemoteCallThread
{
    private readonly WindowsRemoteThread _thread;

    public WindowsRemoteCallThread(WindowsRemoteThread thread) =>
        _thread = thread ?? throw new ArgumentNullException(nameof(thread));

    public uint ThreadId => _thread.ThreadId;

    public bool Wait() => _thread.Wait();

    public uint GetExitCode() => _thread.GetExitCode();

    public void Dispose() => _thread.Dispose();
}
