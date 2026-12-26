using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class HeatmapResultKind : ResultKind<Heatmap>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/heatmap_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Rows = "rows", Columns = "columns", Values = "values", Scale = "scale";
    }

    public override string Id => "heatmap";
    public override string Label => "Heatmap";

    internal override Dictionary<string, object> Fields(Heatmap result, ResultTree tree) => new()
    {
        [Keys.Rows] = new List<object>(result.Rows),
        [Keys.Columns] = new List<object>(result.Columns),
        [Keys.Values] = result.Values.ToArray(),
        [Keys.Scale] = (long)result.Scale,
    };
}
