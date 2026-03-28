# Maple.Memory

![.NET](https://img.shields.io/badge/net10.0-5C2D91?logo=.NET&labelColor=gray)
![C#](https://img.shields.io/badge/C%23-14.0-239120?labelColor=gray)
[![Build Status](https://github.com/Bia10/Maple.Memory/actions/workflows/dotnet.yml/badge.svg?branch=main)](https://github.com/Bia10/Maple.Memory/actions/workflows/dotnet.yml)
[![codecov](https://codecov.io/gh/Bia10/Maple.Memory/branch/main/graph/badge.svg)](https://codecov.io/gh/Bia10/Maple.Memory)
[![Nuget](https://img.shields.io/nuget/v/Maple.Memory?color=purple)](https://www.nuget.org/packages/Maple.Memory/)
[![License](https://img.shields.io/github/license/Bia10/Maple.Memory)](https://github.com/Bia10/Maple.Memory/blob/main/LICENSE)

Allocator adapters, primitive read/write facades, and remote x86 call-stub execution for attached Maple process tooling. Cross-platform, trimmable and AOT/NativeAOT compatible.

## Packages

| Package | NuGet | Description |
| ------- | ----- | ----------- |
| **Maple.Memory** | [![Nuget](https://img.shields.io/nuget/v/Maple.Memory?color=purple)](https://www.nuget.org/packages/Maple.Memory/) | Allocator adapters and higher-level process-memory tooling |
| **Maple.Memory.Execution** | [![Nuget](https://img.shields.io/nuget/v/Maple.Memory.Execution?color=purple)](https://www.nuget.org/packages/Maple.Memory.Execution/) | Remote x86 call-stub generation and execution helpers |

## Example

```csharp
var accessor = new MemoryAccessor(new NullProcessMemory());
_ = accessor.OwnsProcessMemory;
accessor.Dispose();
```

For more examples see [Example Catalogue](#example-catalogue).

## Benchmarks

Benchmarks.

### Detailed Benchmarks

#### Comparison Benchmarks

##### TestBench Benchmark Results

###### Results will be populated here after running `dotnet Build.cs comparison-bench` then `dotnet test`

## Example Catalogue

The following examples are available in [ReadMeTest.cs](src/Maple.Memory.DocTest/ReadMeTest.cs).

### Example - Empty

```csharp
var accessor = new MemoryAccessor(new NullProcessMemory());
_ = accessor.OwnsProcessMemory;
accessor.Dispose();
```

## Public API Reference

See [docs/PublicApi.md](docs/PublicApi.md) for the complete auto-generated public API reference.

> **Note**: `docs/PublicApi.md` is auto-updated by the `ReadMeTest_PublicApi` test on every `dotnet test` run. Do not edit it manually.
