namespace Maple.Memory.Execution;

/// <summary>
/// x86 calling conventions supported by the generic remote call-stub builder.
/// </summary>
public enum X86CallingConvention
{
    Cdecl = 0,
    StdCall,
    ThisCall,
}
