using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class LineChartResultKind : ResultKind<LineChart>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/line_chart_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string XLabel = "x_label", Series = "series", Name = "name", X = "x", Y = "y";
    }

    public override string Id => "line_chart";
    public override string Label => "Line chart";

    internal override Dictionary<string, object> Fields(LineChart result, ResultTree tree) => new()
    {
        [Keys.XLabel] = result.XLabel,
        [Keys.Series] = new List<object>(result.Series.Select(Line)),
    };

    static Dictionary<string, object> Line(Series series) => new()
    {
        [Keys.Name] = series.Name,
        [Keys.X] = series.X.ToArray(),
        [Keys.Y] = series.Y.ToArray(),
    };
}
