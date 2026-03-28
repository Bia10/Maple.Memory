# Public API Reference

## Public API Reference

```csharp
// Maple.Memory
[assembly: System.CLSCompliant(false)]
[assembly: System.Reflection.AssemblyMetadata("IsAotCompatible", "True")]
[assembly: System.Reflection.AssemblyMetadata("IsTrimmable", "True")]
[assembly: System.Reflection.AssemblyMetadata("RepositoryUrl", "https://github.com/Bia10/Maple.Memory/")]
[assembly: System.Resources.NeutralResourcesLanguage("en")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Maple.Memory.Benchmarks")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Maple.Memory.ComparisonBenchmarks")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Maple.Memory.DocTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Maple.Memory.Test")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName=".NET 10.0")]
namespace Maple.Memory
{
    public sealed class MemoryAccessor : System.IDisposable
    {
        public MemoryAccessor(Maple.Process.IRemoteProcessMemory processMemory, Maple.Memory.RemoteProcessMemoryOwnership ownership) { }
        public MemoryAccessor(Maple.Process.IRemoteProcessMemory processMemory, bool ownsProcessMemory = false) { }
        public MemoryAccessor(Maple.Process.IRemoteProcessMemory processMemory, Maple.Process.IRemoteProcessMemoryInspector processMemoryInspector, bool ownsProcessMemory = false) { }
        public MemoryAccessor(Maple.Process.IRemoteProcessMemory processMemory, Maple.Process.IRemoteProcessMemoryInspector? processMemoryInspector, Maple.Memory.RemoteProcessMemoryOwnership ownership) { }
        public bool OwnsProcessMemory { get; }
        public bool SupportsRegionInspection { get; }
        public bool CanReadRange(uint address, int byteCount) { }
        public bool CanWriteRange(uint address, int byteCount) { }
        public void Dispose() { }
        public bool Read(uint address, System.Span<byte> destination) { }
        public bool ReadBool32(uint address) { }
        public byte ReadByte(uint address) { }
        public int ReadInt32(uint address) { }
        public uint ReadPointer(uint address) { }
        public void ReadStable(uint address, System.Span<byte> destination, int maxAttempts = 3) { }
        public uint ReadUInt32(uint address) { }
        public bool TryQuery(uint address, out Maple.Process.ProcessMemoryRegion region) { }
        public bool TryReadBool32(uint address, out bool value) { }
        public bool TryReadByte(uint address, out byte value) { }
        public bool TryReadInt32(uint address, out int value) { }
        public bool TryReadPointer(uint address, out uint value) { }
        public bool TryReadStable(uint address, System.Span<byte> destination, int maxAttempts = 3) { }
        public bool TryReadUInt32(uint address, out uint value) { }
        public bool TryWriteBool32(uint address, bool value) { }
        public bool TryWriteByte(uint address, byte value) { }
        public bool TryWriteInt32(uint address, int value) { }
        public bool TryWritePointer(uint address, uint value) { }
        public bool TryWriteUInt32(uint address, uint value) { }
        public bool Write(uint address, System.ReadOnlySpan<byte> source) { }
        public void WriteBool32(uint address, bool value) { }
        public void WriteByte(uint address, byte value) { }
        public void WriteInt32(uint address, int value) { }
        public void WritePointer(uint address, uint value) { }
        public void WriteUInt32(uint address, uint value) { }
    }
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public sealed class MemoryWriter : System.IDisposable
    {
        public MemoryWriter(Maple.Process.ProcessHandle processHandle, Maple.Process.WindowsProcessMemory processMemory, bool ownsProcessHandle = false, bool ownsProcessMemory = false) { }
        public Maple.Memory.RemoteProcessAllocator Allocator { get; }
        public bool CanCreateRemoteThread { get; }
        public bool HasExited { get; }
        public bool IsAttached { get; }
        public Maple.Memory.MemoryAccessor MemoryAccessor { get; }
        public Maple.Process.ProcessHandle ProcessHandle { get; }
        public int ProcessId { get; }
        public Maple.Process.WindowsProcessMemory ProcessMemory { get; }
        public string ProcessName { get; }
        public void Dispose() { }
        public static Maple.Memory.MemoryWriter Attach(string processName, Maple.Process.WindowsProcessAccess access = 1080) { }
        public static Maple.Memory.MemoryWriter Open(int processId, Maple.Process.WindowsProcessAccess access = 1080) { }
    }
    public sealed class RemoteProcessAllocator : Maple.Native.INativeAllocator, System.IDisposable
    {
        public RemoteProcessAllocator(Maple.Process.IRemoteProcessMemory processMemory, Maple.Memory.RemoteProcessMemoryOwnership ownership) { }
        public RemoteProcessAllocator(Maple.Process.IRemoteProcessMemory processMemory, bool ownsProcessMemory = false) { }
        public bool OwnsProcessMemory { get; }
        public uint Allocate(int size) { }
        public void Dispose() { }
        public void Free(uint address) { }
        public bool Read(uint address, System.Span<byte> destination) { }
        public bool Write(uint address, System.ReadOnlySpan<byte> data) { }
    }
    public enum RemoteProcessMemoryOwnership
    {
        Shared = 0,
        Owned = 1,
    }
}

// Maple.Memory.Execution
[assembly: System.CLSCompliant(false)]
[assembly: System.Reflection.AssemblyMetadata("IsAotCompatible", "True")]
[assembly: System.Reflection.AssemblyMetadata("IsTrimmable", "True")]
[assembly: System.Reflection.AssemblyMetadata("RepositoryUrl", "https://github.com/Bia10/Maple.Memory/")]
[assembly: System.Resources.NeutralResourcesLanguage("en")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Maple.Memory.DocTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Maple.Memory.Execution.Test")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName=".NET 10.0")]
namespace Maple.Memory.Execution
{
    public interface IRemoteCallThread : System.IDisposable
    {
        uint ThreadId { get; }
        uint GetExitCode();
        bool Wait();
    }
    public interface IRemoteFunctionExecutionBackend
    {
        uint Allocate(int size);
        Maple.Memory.Execution.IRemoteCallThread CreateThread(uint startAddress);
        void Free(uint address);
        void PrepareForExecution(uint address, int size);
        bool Write(uint address, System.ReadOnlySpan<byte> data);
    }
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public sealed class MemoryWriterExecutionBackend : Maple.Memory.Execution.IRemoteFunctionExecutionBackend
    {
        public MemoryWriterExecutionBackend(Maple.Memory.MemoryWriter memoryWriter) { }
        public uint Allocate(int size) { }
        public Maple.Memory.Execution.IRemoteCallThread CreateThread(uint startAddress) { }
        public void Free(uint address) { }
        public void PrepareForExecution(uint address, int size) { }
        public bool Write(uint address, System.ReadOnlySpan<byte> data) { }
    }
    public sealed class RemoteFunctionCaller
    {
        public RemoteFunctionCaller(Maple.Memory.Execution.IRemoteFunctionExecutionBackend backend) { }
        public uint Call(uint functionAddress, System.ReadOnlySpan<uint> arguments, Maple.Memory.Execution.X86CallingConvention callingConvention = 1, uint? thisPointer = default) { }
        public uint CallCdecl(uint functionAddress, System.ReadOnlySpan<uint> arguments) { }
        public uint CallStd(uint functionAddress, System.ReadOnlySpan<uint> arguments) { }
        public uint CallThis(uint functionAddress, uint thisPointer, System.ReadOnlySpan<uint> arguments) { }
    }
    public static class ShellcodeFactory
    {
        public static byte[] CreateThreadProcCallStub(uint functionAddress, System.ReadOnlySpan<uint> arguments, Maple.Memory.Execution.X86CallingConvention callingConvention = 1, uint? thisPointer = default) { }
        public static int GetThreadProcCallStubSize(int argumentCount, Maple.Memory.Execution.X86CallingConvention callingConvention = 1) { }
    }
    public enum X86CallingConvention
    {
        Cdecl = 0,
        StdCall = 1,
        ThisCall = 2,
    }
}
```
