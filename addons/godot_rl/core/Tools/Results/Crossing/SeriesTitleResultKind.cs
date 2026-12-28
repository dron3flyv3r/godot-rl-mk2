using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class SeriesTitleResultKind : ResultKind<SeriesTitle>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/series_title_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Place = "place", Name = "name";
    }

    public override string Id => "series_title";
    public override string Label => "Series title";

    internal override Dictionary<string, object> Fields(SeriesTitle result, ResultTree tree) => new()
    {
        [Keys.Place] = (long)result.Place,
        [Keys.Name] = result.Name,
    };
}
