using Godot;
using GodotRL.Discovery;

namespace GodotRL.MultiProcess;

/// <summary>
/// Whether a scene holds a sensor that reads drawn pixels, of either language, also in the game scene its arena copies
/// will copy (<c>runtime/sensors/rendering_sensors.gd</c>). Its workers then need rendering
/// (<c>WorkerArgs.NeedsRendering</c>). Read once, when the run's route is made.
/// </summary>
internal static class RenderingSensors
{
    /// <summary>The script and the method C# calls.</summary>
    [GdMirror(Bridge.Script, Member = "RLBridge")]
    public static class Bridge
    {
        public const string Script = "res://addons/godot_rl/runtime/sensors/rendering_sensors.gd";
        public const string AreBelow = "are_below";
    }

    public static bool In(Node root) => GD.Load<Script>(Bridge.Script).Call(Bridge.AreBelow, root).AsBool();
}
