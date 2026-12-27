using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class ArrowsResultKind : ResultKind<Arrows>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/arrows_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        /// <summary>One of each for every arrow. <c>y</c> is as the tool gave it; <c>y_is_up</c> says where it points.</summary>
        public const string Labels = "labels", X = "x", Y = "y", Tones = "tones", YIsUp = "y_is_up";
        /// <summary>Absent without one.</summary>
        public const string Reach = "reach";
    }

    public override string Id => "arrows";
    public override string Label => "Arrows";

    internal override Dictionary<string, object> Fields(Arrows result, ResultTree tree)
    {
        var fields = new Dictionary<string, object>
        {
            [Keys.Labels] = new List<object>(result.Items.Select(item => item.Label)),
            [Keys.X] = result.Items.Select(item => item.X).ToArray(),
            [Keys.Y] = result.Items.Select(item => item.Y).ToArray(),
            [Keys.Tones] = new List<object>(result.Items.Select(item => (object)(long)item.Tone)),
            [Keys.YIsUp] = result.YIsUp,
        };
        if (result.Reach is { } reach) fields[Keys.Reach] = (double)reach;
        return fields;
    }
}
