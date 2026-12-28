using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class BigNumberResultKind : ResultKind<BigNumber>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/big_number_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Value = "value", Note = "note";
    }

    public override string Id => "big_number";
    public override string Label => "Big number";

    internal override Dictionary<string, object> Fields(BigNumber result, ResultTree tree) => new()
    {
        [Keys.Value] = result.Value,
        [Keys.Note] = result.Note,
    };
}
