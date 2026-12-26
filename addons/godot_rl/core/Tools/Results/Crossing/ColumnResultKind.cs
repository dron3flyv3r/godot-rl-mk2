using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class ColumnResultKind : ResultKind<Column>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/column_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Items = "items";
    }

    public override string Id => "column";
    public override string Label => "Column";

    internal override Dictionary<string, object> Fields(Column result, ResultTree tree) => new()
    {
        [Keys.Items] = tree.Nodes(result.Items),
    };
}
