using Iced.Intel;
using Maple.Native;

namespace Maple.Memory.Execution;

/// <summary>
/// Builds small x86 thread-proc call stubs for remote function execution.
/// </summary>
/// <remarks>
/// The generated shellcode is suitable for use as a remote thread start routine.
/// It invokes the target function, optionally performs cdecl stack cleanup, and then
/// returns with <c>ret 4</c> so the Windows thread bootstrap consumes the one thread parameter.
/// The target function's 32-bit return value remains in <c>EAX</c> and therefore becomes
/// the thread exit code.
/// </remarks>
public static class ShellcodeFactory
{
    private const int X86Bitness = 32;
    private const int PushImmediate32InstructionBytes = 5;
    private const int MoveRegisterImmediate32InstructionBytes = 5;
    private const int CallRegisterInstructionBytes = 2;
    private const int AddStackPointerImmediate8InstructionBytes = 3;
    private const int AddStackPointerImmediate32InstructionBytes = 6;
    private const int ReturnImmediate16InstructionBytes = 3;
    private const ushort ThreadParameterBytes = TypeSizes.Pointer;

    /// <summary>
    /// Builds one x86 thread-proc stub that calls <paramref name="functionAddress"/> using the requested calling convention.
    /// </summary>
    /// <param name="functionAddress">Absolute address of the target function.</param>
    /// <param name="arguments">Stack arguments, expressed in natural left-to-right call order.</param>
    /// <param name="callingConvention">The x86 calling convention used by the target function.</param>
    /// <param name="thisPointer">
    /// Optional <c>ECX</c> receiver for <see cref="X86CallingConvention.ThisCall"/>.
    /// Must be omitted for other calling conventions.
    /// </param>
    public static byte[] CreateThreadProcCallStub(
        uint functionAddress,
        ReadOnlySpan<uint> arguments,
        X86CallingConvention callingConvention = X86CallingConvention.StdCall,
        uint? thisPointer = null
    )
    {
        if (functionAddress == 0)
            throw new ArgumentOutOfRangeException(nameof(functionAddress));

        if (callingConvention == X86CallingConvention.ThisCall)
        {
            if (thisPointer is null)
                throw new ArgumentNullException(nameof(thisPointer));
        }
        else if (thisPointer is not null)
        {
            throw new ArgumentException(
                $"{nameof(thisPointer)} is only valid for {nameof(X86CallingConvention)}.{nameof(X86CallingConvention.ThisCall)}.",
                nameof(thisPointer)
            );
        }

        int stackCleanupBytes = checked(arguments.Length * TypeSizes.Pointer);
        List<Instruction> instructions = new(arguments.Length + 4);

        for (int index = arguments.Length - 1; index >= 0; index--)
            instructions.Add(Instruction.Create(Code.Pushd_imm32, arguments[index]));

        if (callingConvention == X86CallingConvention.ThisCall)
            instructions.Add(Instruction.Create(Code.Mov_r32_imm32, Register.ECX, thisPointer!.Value));

        instructions.Add(Instruction.Create(Code.Mov_r32_imm32, Register.EAX, functionAddress));
        instructions.Add(Instruction.Create(Code.Call_rm32, Register.EAX));

        if (callingConvention == X86CallingConvention.Cdecl && stackCleanupBytes > 0)
            instructions.Add(
                Instruction.Create(
                    stackCleanupBytes <= byte.MaxValue ? Code.Add_rm32_imm8 : Code.Add_rm32_imm32,
                    Register.ESP,
                    (uint)stackCleanupBytes
                )
            );

        instructions.Add(Instruction.Create(Code.Retnd_imm16, ThreadParameterBytes));

        var writer = new ByteArrayCodeWriter(GetThreadProcCallStubSize(arguments.Length, callingConvention));
        Encoder encoder = Encoder.Create(X86Bitness, writer);
        ulong instructionPointer = 0;

        foreach (Instruction instruction in instructions)
            instructionPointer += encoder.Encode(in instruction, instructionPointer);

        return writer.ToArray();
    }

    /// <summary>
    /// Returns the number of bytes required for a stub produced by <see cref="CreateThreadProcCallStub"/>.
    /// </summary>
    public static int GetThreadProcCallStubSize(
        int argumentCount,
        X86CallingConvention callingConvention = X86CallingConvention.StdCall
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(argumentCount);

        int stackCleanupBytes = checked(argumentCount * TypeSizes.Pointer);
        return checked(
            GetArgumentPushBytes(argumentCount)
            + GetThisPointerSetupBytes(callingConvention)
            + MoveRegisterImmediate32InstructionBytes
            + CallRegisterInstructionBytes
            + GetCleanupInstructionBytes(callingConvention, stackCleanupBytes)
            + ReturnImmediate16InstructionBytes
        );
    }

    private static int GetArgumentPushBytes(int argumentCount) =>
        checked(argumentCount * PushImmediate32InstructionBytes);

    private static int GetThisPointerSetupBytes(X86CallingConvention callingConvention) =>
        callingConvention == X86CallingConvention.ThisCall ? MoveRegisterImmediate32InstructionBytes : 0;

    private static int GetCleanupInstructionBytes(X86CallingConvention callingConvention, int stackCleanupBytes)
    {
        if (callingConvention != X86CallingConvention.Cdecl || stackCleanupBytes == 0)
            return 0;

        return stackCleanupBytes <= byte.MaxValue
            ? AddStackPointerImmediate8InstructionBytes
            : AddStackPointerImmediate32InstructionBytes;
    }

    private sealed class ByteArrayCodeWriter(int capacity) : CodeWriter
    {
        private readonly List<byte> _bytes = new(capacity);

        public override void WriteByte(byte value) => _bytes.Add(value);

        public byte[] ToArray() => _bytes.ToArray();
    }
}
