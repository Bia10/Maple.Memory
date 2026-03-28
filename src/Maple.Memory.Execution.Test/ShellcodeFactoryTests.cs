using System.Buffers.Binary;

namespace Maple.Memory.Execution.Test;

public sealed class ShellcodeFactoryTests
{
    [Test]
    public async Task CreateThreadProcCallStub_StdCall_EncodesArgumentsCallAndRet()
    {
        byte[] stub = ShellcodeFactory.CreateThreadProcCallStub(
            0x1234_5678u,
            [0xAAAA_BBBBu, 0xCCCC_DDDDu],
            X86CallingConvention.StdCall
        );

        await Assert.That(stub.Length).IsEqualTo(ShellcodeFactory.GetThreadProcCallStubSize(2));
        await Assert.That(stub[0]).IsEqualTo((byte)0x68);
        await Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(stub.AsSpan(1, 4))).IsEqualTo(0xCCCC_DDDDu);
        await Assert.That(stub[5]).IsEqualTo((byte)0x68);
        await Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(stub.AsSpan(6, 4))).IsEqualTo(0xAAAA_BBBBu);
        await Assert.That(stub[10]).IsEqualTo((byte)0xB8);
        await Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(stub.AsSpan(11, 4))).IsEqualTo(0x1234_5678u);
        await Assert.That(stub[15]).IsEqualTo((byte)0xFF);
        await Assert.That(stub[16]).IsEqualTo((byte)0xD0);
        await Assert.That(stub[17]).IsEqualTo((byte)0xC2);
        await Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(stub.AsSpan(18, 2))).IsEqualTo((ushort)4);
    }

    [Test]
    public async Task CreateThreadProcCallStub_Cdecl_AddsCallerCleanup()
    {
        byte[] stub = ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, [1u, 2u, 3u], X86CallingConvention.Cdecl);

        int cleanupOffset = (3 * 5) + 7;

        await Assert.That(stub[cleanupOffset]).IsEqualTo((byte)0x83);
        await Assert.That(stub[cleanupOffset + 1]).IsEqualTo((byte)0xC4);
        await Assert.That(stub[cleanupOffset + 2]).IsEqualTo((byte)12);
        await Assert.That(stub[cleanupOffset + 3]).IsEqualTo((byte)0xC2);
        await Assert
            .That(BinaryPrimitives.ReadUInt16LittleEndian(stub.AsSpan(cleanupOffset + 4, 2)))
            .IsEqualTo((ushort)4);
    }

    [Test]
    public async Task CreateThreadProcCallStub_ThisCall_MovesReceiverIntoEcx()
    {
        byte[] stub = ShellcodeFactory.CreateThreadProcCallStub(
            0x1234_5678u,
            [0x1111_2222u],
            X86CallingConvention.ThisCall,
            thisPointer: 0x0BAD_F00Du
        );

        await Assert.That(stub[0]).IsEqualTo((byte)0x68);
        await Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(stub.AsSpan(1, 4))).IsEqualTo(0x1111_2222u);
        await Assert.That(stub[5]).IsEqualTo((byte)0xB9);
        await Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(stub.AsSpan(6, 4))).IsEqualTo(0x0BAD_F00Du);
        await Assert.That(stub[10]).IsEqualTo((byte)0xB8);
        await Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(stub.AsSpan(11, 4))).IsEqualTo(0x1234_5678u);
        await Assert.That(stub[17]).IsEqualTo((byte)0xC2);
        await Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(stub.AsSpan(18, 2))).IsEqualTo((ushort)4);
    }

    [Test]
    public async Task CreateThreadProcCallStub_CdeclLargeCleanup_UsesImm32Add()
    {
        uint[] arguments = Enumerable.Range(0, 70).Select(static value => (uint)value).ToArray();

        byte[] stub = ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, arguments, X86CallingConvention.Cdecl);

        int cleanupOffset = arguments.Length * 5 + 7;
        await Assert.That(stub[cleanupOffset]).IsEqualTo((byte)0x81);
        await Assert.That(stub[cleanupOffset + 1]).IsEqualTo((byte)0xC4);
        await Assert.That(BinaryPrimitives.ReadInt32LittleEndian(stub.AsSpan(cleanupOffset + 2, 4))).IsEqualTo(280);
    }

    [Test]
    public async Task CreateThreadProcCallStub_ThisCallWithoutReceiver_Throws()
    {
        await Assert
            .That(() => ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, [], X86CallingConvention.ThisCall))
            .Throws<ArgumentNullException>();
    }

    [Test]
    public async Task CreateThreadProcCallStub_ReceiverOnNonThisCall_Throws()
    {
        await Assert
            .That(() => ShellcodeFactory.CreateThreadProcCallStub(0x1234_5678u, [], X86CallingConvention.StdCall, 1u))
            .Throws<ArgumentException>();
    }
}
