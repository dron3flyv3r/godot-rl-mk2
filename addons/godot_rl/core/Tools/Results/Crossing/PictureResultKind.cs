using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

public sealed class PictureResultKind : ResultKind<PictureView>
{
    internal const string Script = "res://addons/godot_rl/editor/tools/results/picture_result.gd";

    [GdMirror(Script, Member = "RLKeys")]
    public static class Keys
    {
        public const string Picture = "picture", Caption = "caption";
    }

    public override string Id => "picture";
    public override string Label => "Picture";

    internal override Dictionary<string, object> Fields(PictureView result, ResultTree tree) => new()
    {
        [Keys.Picture] = PictureForm.Of(result.Picture),
        [Keys.Caption] = result.Caption,
    };
}
