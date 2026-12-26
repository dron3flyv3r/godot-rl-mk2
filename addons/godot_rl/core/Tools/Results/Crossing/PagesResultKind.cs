using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class PagesResultKind : ResultKind<Pages>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/pages_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Items = "items";
    }

    public override string Id => "pages";
    public override string Label => "Pages";

    internal override Dictionary<string, object> Fields(Pages result, ResultTree tree) => new()
    {
        [Keys.Items] = tree.Nodes(result.Items),
    };
}
