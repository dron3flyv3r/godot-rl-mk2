using GodotRL.Discovery;

namespace GodotRL.Tools;

[GdMirror(PictureStripResultKind.Script, Member = "RLStripLayout")]
public enum StripLayout : byte
{
    /// <summary>One line that scrolls sideways, such as the steps of an episode.</summary>
    Row,
    /// <summary>As many lines as they need, such as the answers of all filters.</summary>
    Grid,
}
