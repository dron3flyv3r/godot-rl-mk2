using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class SharesResultKind : ResultKind<Shares>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/shares_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Rows = "rows";
        /// <summary>Of each row.</summary>
        public const string Label = "label", Parts = "parts";
        /// <summary>Of each part.</summary>
        public const string Name = "name", Count = "count", Tone = "tone";
    }

    public override string Id => "shares";
    public override string Label => "Shares";

    internal override Dictionary<string, object> Fields(Shares result, ResultTree tree) => new()
    {
        [Keys.Rows] = new List<object>(result.Rows.Select(row => new Dictionary<string, object>
        {
            [Keys.Label] = row.Label,
            [Keys.Parts] = new List<object>(row.Parts.Select(PartOf)),
        })),
    };

    static Dictionary<string, object> PartOf(SharePart part) => new()
    {
        [Keys.Name] = part.Name,
        [Keys.Count] = (long)part.Count,
        [Keys.Tone] = (long)part.Tone,
    };
}
