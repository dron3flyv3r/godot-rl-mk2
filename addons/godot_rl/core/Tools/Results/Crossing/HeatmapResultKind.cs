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
        /// <summary>Only when the heatmap has them. A band is its first column and how many it covers.</summary>
        public const string LowTitle = "low_title", HighTitle = "high_title", ColumnName = "column_name", Bands = "bands", BandsTitle = "bands_title",
            Label = "label", First = "first", Count = "count";
    }

    public override string Id => "heatmap";
    public override string Label => "Heatmap";

    internal override Dictionary<string, object> Fields(Heatmap result, ResultTree tree)
    {
        var fields = new Dictionary<string, object>
        {
            [Keys.Rows] = new List<object>(result.Rows),
            [Keys.Columns] = new List<object>(result.Columns),
            [Keys.Values] = result.Values.ToArray(),
            [Keys.Scale] = (long)result.Scale,
        };
        if (result.Sides is { } sides) (fields[Keys.LowTitle], fields[Keys.HighTitle]) = (sides.Low, sides.High);
        if (result.ColumnName.Length > 0) fields[Keys.ColumnName] = result.ColumnName;
        if (result.Bands.Count > 0) fields[Keys.Bands] = new List<object>(result.Bands.Select(Band));
        if (result.BandsTitle.Length > 0) fields[Keys.BandsTitle] = result.BandsTitle;
        tree.AddPicks(fields, result);
        return fields;
    }

    static Dictionary<string, object> Band(HeatmapBand band) => new() { [Keys.Label] = band.Label, [Keys.First] = (long)band.First, [Keys.Count] = (long)band.Count };
}
