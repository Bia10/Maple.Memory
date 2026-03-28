using System.Runtime.Versioning;
using Maple.Process;

namespace Maple.Memory.Test;

[SupportedOSPlatform("windows")]
public sealed class MemoryWriterTests
{
    [Test]
    public async Task Open_CurrentProcess_ExposesFacadeAndRegionQuery()
    {
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var writer = MemoryWriter.Open(currentProcess.Id, WindowsProcessAccess.Default);

        await Assert.That(writer.ProcessId).IsEqualTo(currentProcess.Id);
        await Assert.That(writer.ProcessName).IsEqualTo(currentProcess.ProcessName);
        await Assert.That(writer.IsAttached).IsTrue();
        await Assert.That(writer.CanCreateRemoteThread).IsFalse();
        await Assert.That(writer.ProcessHandle).IsNotNull();
        await Assert.That(writer.ProcessMemory).IsNotNull();
        await Assert.That(writer.MemoryAccessor).IsNotNull();
        await Assert.That(writer.Allocator).IsNotNull();
        await Assert
            .That(writer.ProcessHandle.GetMainModule().ModuleName)
            .IsEqualTo(currentProcess.MainModule!.ModuleName);

        nuint mainModuleAddress = (nuint)currentProcess.MainModule!.BaseAddress;
        ProcessMemoryRegion region = writer.ProcessMemory.Query(mainModuleAddress);
        await Assert.That(region.Contains(mainModuleAddress)).IsTrue();
    }

    [Test]
    public async Task Dispose_WhenOwned_DisposesFacadeComponents()
    {
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        var writer = MemoryWriter.Open(currentProcess.Id, WindowsProcessAccess.Default);
        MemoryAccessor accessor = writer.MemoryAccessor;

        writer.Dispose();

        await Assert.That(writer.IsAttached).IsFalse();
        await Assert.That(() => accessor.ReadUInt32(0x1000u)).Throws<ObjectDisposedException>();
        await Assert.That(() => writer.Allocator.Allocate(sizeof(uint))).Throws<ObjectDisposedException>();
        await Assert.That(() => writer.ProcessHandle.GetMainModule()).Throws<ObjectDisposedException>();
        await Assert
            .That(() => writer.ProcessMemory.Query((nuint)currentProcess.MainModule!.BaseAddress))
            .Throws<ObjectDisposedException>();
    }

    [Test]
    public async Task Dispose_WhenBorrowed_LeavesInnerResourcesOpen()
    {
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var processHandle = ProcessHandle.Open(currentProcess.Id, WindowsProcessAccess.Default);
        using var processMemory = WindowsProcessMemory.Open(processHandle, WindowsProcessAccess.Default);

        var writer = new MemoryWriter(processHandle, processMemory);
        writer.Dispose();

        await Assert.That(processHandle.IsAttached).IsTrue();

        nuint mainModuleAddress = (nuint)currentProcess.MainModule!.BaseAddress;
        ProcessMemoryRegion region = processMemory.Query(mainModuleAddress);
        await Assert.That(region.Contains(mainModuleAddress)).IsTrue();
    }

    [Test]
    public async Task Open_RemoteExecutionAccess_ReportsRemoteThreadCapability()
    {
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var writer = MemoryWriter.Open(currentProcess.Id, WindowsProcessAccess.RemoteExecution);

        await Assert.That(writer.CanCreateRemoteThread).IsTrue();
    }
}
