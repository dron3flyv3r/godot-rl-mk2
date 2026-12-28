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
        /// <summary>Only when there are any.</summary>
        public const string WarnedBins = "warned_bins";
    }

    public override string Id => "histogram";
    public override string Label => "Histogram";

    internal override Dictionary<string, object> Fields(Histogram result, ResultTree tree)
    {
        var fields = new Dictionary<string, object>
        {
            [Keys.Edges] = result.Edges.ToArray(),
            [Keys.Counts] = result.Counts.Select(count => (float)count).ToArray(),
        };
        if (result.WarnedBins.Count > 0) fields[Keys.WarnedBins] = new List<object>(result.WarnedBins.Select(bin => (object)(long)bin));
        return fields;
    }
}
