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
        /// <summary>Only when the bars have them.</summary>
        public const string Notes = "notes", LabelTitle = "label_title", NoteTitle = "note_title", LowTitle = "low_title", HighTitle = "high_title";
    }

    public override string Id => "bars";
    public override string Label => "Bars";

    internal override Dictionary<string, object> Fields(Bars result, ResultTree tree)
    {
        var fields = new Dictionary<string, object>
        {
            [Keys.Labels] = new List<object>(result.Labels),
            [Keys.Values] = result.Values.ToArray(),
            [Keys.Format] = (long)result.Format,
        };
        if (result.Notes.Count > 0) fields[Keys.Notes] = new List<object>(result.Notes);
        if (result.LabelTitle.Length > 0) fields[Keys.LabelTitle] = result.LabelTitle;
        if (result.NoteTitle.Length > 0) fields[Keys.NoteTitle] = result.NoteTitle;
        if (result.Sides is { } sides) (fields[Keys.LowTitle], fields[Keys.HighTitle]) = (sides.Low, sides.High);
        return fields;
    }
}
