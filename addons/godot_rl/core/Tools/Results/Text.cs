using GodotRL.Discovery;

namespace GodotRL.Tools;

[GdMirror(TextResultKind.Script, Member = "RLTextTone")]
public enum TextTone : byte
{
    Normal,
    Good,
    Warning,
    Problem,
    /// <summary>Secondary: how to read the rest, or what did not turn up.</summary>
    Note,
}

public sealed record Text(string Value, TextTone Tone = TextTone.Normal) : Result;
