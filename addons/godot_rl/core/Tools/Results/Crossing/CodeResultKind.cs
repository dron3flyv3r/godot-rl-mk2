using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class CodeResultKind : ResultKind<Code>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/code_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Name = "name", Source = "source";
    }

    public override string Id => "code";
    public override string Label => "Code";

    internal override Dictionary<string, object> Fields(Code result, ResultTree tree) => new()
    {
        [Keys.Name] = result.Name,
        [Keys.Source] = result.Source,
    };
}
