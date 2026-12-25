namespace GodotRL.Distributed.Wire;

/// <summary>
/// The protocol's fixed facts. <see cref="Version"/> goes up with every change to a message's layout; <c>Hello</c> (id 1)
/// and <c>Refused</c> (id 2) never change, so two versions can always refuse each other cleanly.
/// </summary>
public static class WireProtocol
{
    public const ushort Version = 7;
    /// <summary>The largest frame either side accepts (512 MiB, a round of image observations); a larger length prefix closes the channel.</summary>
    public const int MaxFrameBytes = 512 << 20;
    /// <summary>Bytes of a frame's length prefix (u32, little-endian).</summary>
    public const int LengthBytes = 4;
}
