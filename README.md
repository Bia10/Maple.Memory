# Maple.Memory

![.NET](https://img.shields.io/badge/net10.0-5C2D91?logo=.NET&labelColor=gray)
![C#](https://img.shields.io/badge/C%23-14.0-239120?labelColor=gray)
[![Build Status](https://github.com/Bia10/Maple.Memory/actions/workflows/dotnet.yml/badge.svg?branch=main)](https://github.com/Bia10/Maple.Memory/actions/workflows/dotnet.yml)
[![codecov](https://codecov.io/gh/Bia10/Maple.Memory/branch/main/graph/badge.svg)](https://codecov.io/gh/Bia10/Maple.Memory)
[![Nuget](https://img.shields.io/nuget/v/Maple.Memory?color=purple)](https://www.nuget.org/packages/Maple.Memory/)
[![License](https://img.shields.io/github/license/Bia10/Maple.Memory)](https://github.com/Bia10/Maple.Memory/blob/main/LICENSE)

Allocator adapters, primitive read/write facades, and remote x86 call-stub execution for attached Maple process tooling. Windows-only, trimmable and AOT/NativeAOT compatible.

## Packages

| Package | NuGet | Description |
| ------- | ----- | ----------- |
| **Maple.Memory** | [![Nuget](https://img.shields.io/nuget/v/Maple.Memory?color=purple)](https://www.nuget.org/packages/Maple.Memory/) | Allocator adapters and higher-level process-memory tooling |
| **Maple.Memory.Execution** | [![Nuget](https://img.shields.io/nuget/v/Maple.Memory.Execution?color=purple)](https://www.nuget.org/packages/Maple.Memory.Execution/) | Remote x86 call-stub generation and execution helpers |

## Example

```csharp
// Attach to a process and read/write primitive values
using var processMemory = new NullProcessMemory();
using var accessor = new MemoryAccessor(processMemory, ownsProcessMemory: false);

// Typed reads: byte, int32, uint32, pointer, bool32
accessor.TryReadInt32(0x00AB_0100u, out int hp);
accessor.TryReadPointer(0x00AB_0200u, out uint baseAddr);

// Typed writes
accessor.TryWriteInt32(0x00AB_0100u, 9999);
accessor.TryWriteByte(0x00AB_0300u, 0xFF);

// Stable reads retry until two consecutive snapshots match
Span<byte> snapshot = stackalloc byte[16];
accessor.TryReadStable(0x00AB_0400u, snapshot, maxAttempts: 3);
```

## Example Catalogue

The following examples are available in [ReadMeTest.cs](src/Maple.Memory.DocTest/ReadMeTest.cs).

### Example - ShellcodeFactory

```csharp
// Build x86 call stubs for remote thread execution
byte[] stdcallStub = Execution.ShellcodeFactory.CreateThreadProcCallStub(
    functionAddress: 0x00AB_CDEFu,
    arguments: [100u, 200u]
);

byte[] cdeclStub = Execution.ShellcodeFactory.CreateThreadProcCallStub(
    functionAddress: 0x00AB_CDEFu,
    arguments: [100u, 200u],
    callingConvention: Execution.X86CallingConvention.Cdecl
);

byte[] thiscallStub = Execution.ShellcodeFactory.CreateThreadProcCallStub(
    functionAddress: 0x00AB_CDEFu,
    arguments: [100u],
    callingConvention: Execution.X86CallingConvention.ThisCall,
    thisPointer: 0xDEAD_BEEFu
);
```

## Public API Reference

See [docs/PublicApi.md](docs/PublicApi.md) for the complete auto-generated public API reference.

> **Note**: `docs/PublicApi.md` is auto-updated by the `ReadMeTest_PublicApi` test on every `dotnet test` run. Do not edit it manually.
