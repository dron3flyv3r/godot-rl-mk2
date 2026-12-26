using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class TextResultKind : ResultKind<Text>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/text_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Value = "value", Tone = "tone";
    }

    public override string Id => "text";
    public override string Label => "Text";

    internal override Dictionary<string, object> Fields(Text result, ResultTree tree) => new()
    {
        [Keys.Value] = result.Value,
        [Keys.Tone] = (long)result.Tone,
    };
}
