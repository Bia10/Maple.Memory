#pragma warning disable CA2007 // ConfigureAwait
#pragma warning disable CA1822 // Mark as static

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using PublicApiGenerator;

namespace Maple.Memory.DocTest;

[NotInParallel]
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public partial class ReadMeTest
{
    static readonly string s_testSourceFilePath = SourceFile();
    static readonly string s_rootDirectory =
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(s_testSourceFilePath)!, "..", ".."))
        + Path.DirectorySeparatorChar;
    static readonly string s_readmeFilePath = s_rootDirectory + "README.md";

    [Test]
    public void ReadMeTest_MemoryAccessor()
    {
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
    }

    [Test]
    public void ReadMeTest_ShellcodeFactory()
    {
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
    }

#if NET10_0
    [Test]
#endif
    public void ReadMeTest_UpdateExampleCodeInMarkdown()
    {
        if (!File.Exists(s_readmeFilePath))
        {
            return;
        }

        var readmeLines = File.ReadAllLines(s_readmeFilePath);
        var testSourceLines = File.ReadAllLines(s_testSourceFilePath);

        var testBlocksToUpdate = new (string StartLineContains, string ReadmeLineBeforeCodeBlock)[]
        {
            (nameof(ReadMeTest_MemoryAccessor) + "()", "## Example"),
            (nameof(ReadMeTest_ShellcodeFactory) + "()", "### Example - ShellcodeFactory"),
        };

        readmeLines = UpdateReadme(
            testSourceLines,
            readmeLines,
            testBlocksToUpdate,
            sourceStartLineOffset: 2,
            "    }",
            sourceEndLineOffset: 0,
            sourceWhitespaceToRemove: 8
        );

        var newReadme = string.Join(Environment.NewLine, readmeLines) + Environment.NewLine;
        File.WriteAllText(s_readmeFilePath, newReadme, System.Text.Encoding.UTF8);
    }

#if NET10_0
    [Test]
#endif
    public void ReadMeTest_PublicApi()
    {
        var publicApiFilePath = Path.Combine(s_rootDirectory, "docs", "PublicApi.md");
        if (!File.Exists(publicApiFilePath))
        {
            return;
        }

        var memoryApi = typeof(MemoryAccessor).Assembly.GeneratePublicApi();
        var executionApi = typeof(Execution.ShellcodeFactory).Assembly.GeneratePublicApi();
        var combinedApi =
            $"// Maple.Memory{Environment.NewLine}{memoryApi}{Environment.NewLine}{Environment.NewLine}// Maple.Memory.Execution{Environment.NewLine}{executionApi}";

        var apiLines = File.ReadAllLines(publicApiFilePath);
        apiLines = ReplaceReadmeLines(apiLines, [combinedApi], "## Public API Reference", "```csharp", 1, "```", 0);
        var newContent = string.Join(Environment.NewLine, apiLines) + Environment.NewLine;
        File.WriteAllText(publicApiFilePath, newContent, System.Text.Encoding.UTF8);
    }

    // ─────────────────────────────────────────────────────────────
    // INFRASTRUCTURE — do not modify
    // ─────────────────────────────────────────────────────────────

    static string[] UpdateReadme(
        string[] sourceLines,
        string[] readmeLines,
        (string StartLineContains, string ReadmeLineBefore)[] blocksToUpdate,
        int sourceStartLineOffset,
        string sourceEndLineStartsWith,
        int sourceEndLineOffset,
        int sourceWhitespaceToRemove,
        string readmeStartLineStartsWith = "```csharp",
        int readmeStartLineOffset = 1,
        string readmeEndLineStartsWith = "```",
        int readmeEndLineOffset = 0
    )
    {
        foreach (var (startLineContains, readmeLineBeforeBlock) in blocksToUpdate)
        {
            var sourceExampleLines = SnipLines(
                sourceLines,
                startLineContains,
                sourceStartLineOffset,
                sourceEndLineStartsWith,
                sourceEndLineOffset,
                sourceWhitespaceToRemove
            );
            readmeLines = ReplaceReadmeLines(
                readmeLines,
                sourceExampleLines,
                readmeLineBeforeBlock,
                readmeStartLineStartsWith,
                readmeStartLineOffset,
                readmeEndLineStartsWith,
                readmeEndLineOffset
            );
        }
        return readmeLines;
    }

    static string[] ReplaceReadmeLines(
        string[] readmeLines,
        string[] newLines,
        string readmeLineBeforeBlock,
        string readmeStartLineStartsWith,
        int readmeStartLineOffset,
        string readmeEndLineStartsWith,
        int readmeEndLineOffset
    )
    {
        var beforeIndex = Array.FindIndex(
            readmeLines,
            l => l.StartsWith(readmeLineBeforeBlock, StringComparison.Ordinal)
        );
        if (beforeIndex < 0)
        {
            throw new ArgumentException($"README line '{readmeLineBeforeBlock}' not found.");
        }

        var replaceStart =
            Array.FindIndex(
                readmeLines,
                beforeIndex,
                l => l.StartsWith(readmeStartLineStartsWith, StringComparison.Ordinal)
            ) + readmeStartLineOffset;
        Debug.Assert(replaceStart >= 0);
        var replaceEnd =
            Array.FindIndex(
                readmeLines,
                replaceStart,
                l => l.StartsWith(readmeEndLineStartsWith, StringComparison.Ordinal)
            ) + readmeEndLineOffset;

        return readmeLines[..replaceStart].AsEnumerable().Concat(newLines).Concat(readmeLines[replaceEnd..]).ToArray();
    }

    static string[] SnipLines(
        string[] sourceLines,
        string startLineContains,
        int startLineOffset,
        string endLineStartsWith,
        int endLineOffset,
        int whitespaceToRemove = 8
    )
    {
        var start =
            Array.FindIndex(sourceLines, l => l.Contains(startLineContains, StringComparison.Ordinal))
            + startLineOffset;
        var end =
            Array.FindIndex(sourceLines, start, l => l.StartsWith(endLineStartsWith, StringComparison.Ordinal))
            + endLineOffset;
        return sourceLines[start..end]
            .Select(l => l.Length > whitespaceToRemove ? l.Remove(0, whitespaceToRemove) : l.TrimStart())
            .ToArray();
    }

    static string SourceFile([CallerFilePath] string sourceFilePath = "") => sourceFilePath;

    /// <summary>
    /// Minimal no-op process memory for ReadMeTest examples.
    /// </summary>
    private sealed class NullProcessMemory : Process.IRemoteProcessMemory
    {
        public uint Allocate(int size) => 0;

        public bool Read(uint address, Span<byte> destination) => false;

        public bool Write(uint address, ReadOnlySpan<byte> data) => false;

        public void Free(uint address) { }

        public void Dispose() { }
    }
}
