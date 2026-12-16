using GodotRL.Curriculum;
using GodotRL.Discovery;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>The wire value of <see cref="Curriculum.StageRef.None"/>: no curriculum stage.</summary>
    [GdMirror(Script, Member = "StageRef")]
    public static class StageRefWire
    {
        public static readonly int None = StageRef.None.Index;
    }

    /// <summary>The wire value of <see cref="Curriculum.TableVersion.None"/>: no curriculum table.</summary>
    [GdMirror(Script, Member = "TableVersion")]
    public static class TableVersionWire
    {
        public static readonly int None = TableVersion.None.ToWire();
    }
}
