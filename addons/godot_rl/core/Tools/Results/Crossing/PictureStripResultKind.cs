using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class PictureStripResultKind : ResultKind<PictureStrip>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/picture_strip_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Items = "items", Layout = "layout", Format = "format", HasBars = "has_bars";
        /// <summary>Of an item; a value only when it has one.</summary>
        public const string Picture = "picture", Label = "label", Value = "value";
    }

    public override string Id => "picture_strip";
    public override string Label => "Picture strip";

    internal override Dictionary<string, object> Fields(PictureStrip result, ResultTree tree)
    {
        var ranges = result.Items.Select(item => item.Picture).Where(picture => picture.Range is null && picture.Numbers.Count > 0)
            .GroupBy(picture => picture.Scale).ToDictionary(alike => alike.Key, PictureRange.Of);
        var fields = new Dictionary<string, object>
        {
            [Keys.Items] = new List<object>(result.Items.Select(item => Item(item, ranges.GetValueOrDefault(item.Picture.Scale)))),
            [Keys.Layout] = (long)result.Layout,
            [Keys.Format] = (long)result.Format,
            [Keys.HasBars] = result.HasBars,
        };
        tree.AddPicks(fields, result);
        return fields;
    }

    static Dictionary<string, object> Item(PictureItem item, (float Low, float High) range)
    {
        var form = new Dictionary<string, object> { [Keys.Picture] = PictureForm.Of(item.Picture, range), [Keys.Label] = item.Label };
        if (item.Value is { } value) form[Keys.Value] = (double)value;
        return form;
    }
}
