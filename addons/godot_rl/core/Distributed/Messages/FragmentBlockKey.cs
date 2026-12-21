using GodotRL.Keys;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// Typed name of an extension block in a <see cref="Fragment"/> (<c>team_frames</c>, <c>lab.selfplay/matches</c>).
/// Declared once as <c>static readonly</c> beside the code that writes and reads the block; an outside block carries a
/// dotted owner.
/// </summary>
public sealed class FragmentBlockKey : Key
{
    public FragmentBlockKey(string name, string? label = null) : base(name, label) { }
}
