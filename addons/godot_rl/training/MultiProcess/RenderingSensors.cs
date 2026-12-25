using Godot;
using GodotRL.Bridge;

namespace GodotRL.MultiProcess;

/// <summary>
/// Whether a scene holds a sensor that reads drawn pixels, of either language
/// (<see cref="RLContract.Sensor.NeedsRendering"/>). Its workers then need rendering (<c>WorkerArgs.NeedsRendering</c>).
/// Read once, when the run's route is made.
/// </summary>
internal static class RenderingSensors
{
    public static bool In(Node root)
    {
        if (IsRenderingSensor(root)) return true;
        foreach (var child in root.GetChildren())
            if (In(child)) return true;
        return false;
    }

    static bool IsRenderingSensor(Node node) =>
        node.HasMethod(RLContract.Sensor.NeedsRendering) && node.Call(RLContract.Sensor.NeedsRendering).AsBool();
}
