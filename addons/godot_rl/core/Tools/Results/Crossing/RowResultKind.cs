using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class RowResultKind : ResultKind<Row>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/row_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Items = "items";

        /// <summary>A float array, see <see cref="Row.Shares"/>.</summary>
        public const string Shares = "shares";
    }

    public override string Id => "row";
    public override string Label => "Row";

    internal override Dictionary<string, object> Fields(Row result, ResultTree tree) => new()
    {
        [Keys.Items] = tree.Nodes(result.Items),
        [Keys.Shares] = result.Shares.ToArray(),
    };
}
