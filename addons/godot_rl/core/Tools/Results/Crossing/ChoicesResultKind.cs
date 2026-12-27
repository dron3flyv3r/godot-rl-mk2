using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class ChoicesResultKind : ResultKind<Choices>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/choices_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        /// <summary>One of each for every button.</summary>
        public const string Labels = "labels", Notes = "notes", Tones = "tones";
    }

    public override string Id => "choices";
    public override string Label => "Choices";

    internal override Dictionary<string, object> Fields(Choices result, ResultTree tree)
    {
        var fields = new Dictionary<string, object>
        {
            [Keys.Labels] = new List<object>(result.Items.Select(item => item.Label)),
            [Keys.Notes] = new List<object>(result.Items.Select(item => item.Note)),
            [Keys.Tones] = new List<object>(result.Items.Select(item => (object)(long)item.Tone)),
        };
        tree.AddPicks(fields, result);
        return fields;
    }
}
