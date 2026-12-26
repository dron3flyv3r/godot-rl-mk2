using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class CardResultKind : ResultKind<Card>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/card_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Title = "title", Hint = "hint", Body = "body";
    }

    public override string Id => "card";
    public override string Label => "Card";

    internal override Dictionary<string, object> Fields(Card result, ResultTree tree) => new()
    {
        [Keys.Title] = result.Title,
        [Keys.Hint] = result.Hint,
        [Keys.Body] = tree.Node(result.Body),
    };
}
