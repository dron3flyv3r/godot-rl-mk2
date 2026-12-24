using GodotRL.Discovery;
using GodotRL.SelfPlay;

namespace GodotRL.Academy;

/// <summary>Who plays a side, for the Agent dock (<c>side_player_state.gd</c>, whose <c>Kind</c> begins with these).</summary>
internal enum SidePlayerKind { Newest = 0, Saved = 1, Listed = 2 }

/// <summary>Who plays one side of a match in training, as GDScript reads it.</summary>
internal readonly record struct SidePlayerInfo(SidePlayerKind Kind, string Name = "", int Version = 0, long Step = 0, float? Rating = null)
{
    [GdMirror("res://addons/godot_rl/runtime/debug/records/side_player_state.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Kind = "kind", Name = "name", Version = "version", Step = "step", Rating = "rating";
    }

    public Godot.Collections.Dictionary ToGodot()
    {
        var data = new Godot.Collections.Dictionary
        {
            [Keys.Kind] = (int)Kind, [Keys.Name] = Name, [Keys.Version] = Version, [Keys.Step] = Step,
        };
        if (Rating is { } rating) data[Keys.Rating] = rating;
        return data;
    }
}
