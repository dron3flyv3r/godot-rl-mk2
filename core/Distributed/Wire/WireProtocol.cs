namespace GodotRL.Distributed.Wire;

/// <summary>
/// The protocol's fixed facts. <see cref="Version"/> goes up with every change to a message's layout; <c>Hello</c> (id 1)
/// and <c>Refused</c> (id 2) never change, so two versions can always refuse each other cleanly.
/// </summary>
public static class WireProtocol
{
    public const ushort Version = 4;
    /// <summary>The largest frame either side accepts (64 MiB); a larger length prefix closes the channel.</summary>
    public const int MaxFrameBytes = 64 << 20;
    /// <summary>Bytes of a frame's length prefix (u32, little-endian).</summary>
    public const int LengthBytes = 4;
}
