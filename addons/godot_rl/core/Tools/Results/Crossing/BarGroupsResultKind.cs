using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class BarGroupsResultKind : ResultKind<BarGroups>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/bar_groups_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Labels = "labels", Series = "series", Format = "format";
        /// <summary>Of each series.</summary>
        public const string Name = "name", Values = "values";
    }

    public override string Id => "bar_groups";
    public override string Label => "Bar groups";

    internal override Dictionary<string, object> Fields(BarGroups result, ResultTree tree) => new()
    {
        [Keys.Labels] = new List<object>(result.Labels),
        [Keys.Series] = new List<object>(result.Series.Select(series => new Dictionary<string, object>
        {
            [Keys.Name] = series.Name,
            [Keys.Values] = series.Values.ToArray(),
        })),
        [Keys.Format] = (long)result.Format,
    };
}
