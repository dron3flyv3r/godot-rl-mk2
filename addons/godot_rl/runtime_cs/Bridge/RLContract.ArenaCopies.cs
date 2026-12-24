using GodotRL.Discovery;
using Godot;

namespace GodotRL.Bridge;

internal static partial class RLContract
{
    /// <summary>
    /// Members of the arena copies nodes (<c>RLArenaCopies</c>, <c>RLArenaCopies3D</c>, generated from
    /// <c>runtime/env/arena_copies_leaf.gd.template</c>) that C# reaches through <c>ArenaCopiesNode</c>.
    /// </summary>
    [GdMirror(Script, Member = "RLArenaCopiesContract")]
    public static class ArenaCopies
    {
        public static readonly StringName Protocol = "_rl_arena_copies", Copies = "copies", CopyAt = "copy_at", Scene = "scene",
            TrainedBehaviors = "trained_behaviors";
    }
}
