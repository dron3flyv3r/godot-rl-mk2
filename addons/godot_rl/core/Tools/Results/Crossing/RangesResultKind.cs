using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class RangesResultKind : ResultKind<Ranges>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/ranges_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        /// <summary>One of each for every row.</summary>
        public const string Labels = "labels", Values = "values", Lows = "lows", Highs = "highs";
        public const string Format = "format";
    }

    public override string Id => "ranges";
    public override string Label => "Ranges";

    internal override Dictionary<string, object> Fields(Ranges result, ResultTree tree) => new()
    {
        [Keys.Labels] = new List<object>(result.Rows.Select(row => row.Label)),
        [Keys.Values] = result.Rows.Select(row => row.Value).ToArray(),
        [Keys.Lows] = result.Rows.Select(row => row.Low).ToArray(),
        [Keys.Highs] = result.Rows.Select(row => row.High).ToArray(),
        [Keys.Format] = (long)result.Format,
    };
}
