namespace Maple.Memory;

/// <summary>
/// Describes whether a Maple.Memory wrapper owns the underlying remote-process memory backend.
/// </summary>
public enum RemoteProcessMemoryOwnership
{
    /// <summary>
    /// The wrapper borrows the backend and will not dispose it.
    /// </summary>
    Shared = 0,

    /// <summary>
    /// The wrapper owns the backend and will dispose it when the wrapper is disposed.
    /// </summary>
    Owned,
}
