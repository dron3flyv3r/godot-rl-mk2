using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class BarsResultKind : ResultKind<Bars>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/bars_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Labels = "labels", Values = "values", Format = "format";
    }

    public override string Id => "bars";
    public override string Label => "Bars";

    internal override Dictionary<string, object> Fields(Bars result, ResultTree tree) => new()
    {
        [Keys.Labels] = new List<object>(result.Labels),
        [Keys.Values] = result.Values.ToArray(),
        [Keys.Format] = (long)result.Format,
    };
}
