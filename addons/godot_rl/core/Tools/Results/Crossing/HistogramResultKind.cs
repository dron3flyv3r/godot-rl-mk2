using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class HistogramResultKind : ResultKind<Histogram>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/histogram_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Edges = "edges", Counts = "counts";
    }

    public override string Id => "histogram";
    public override string Label => "Histogram";

    internal override Dictionary<string, object> Fields(Histogram result, ResultTree tree) => new()
    {
        [Keys.Edges] = result.Edges.ToArray(),
        [Keys.Counts] = result.Counts.Select(count => (float)count).ToArray(),
    };
}
