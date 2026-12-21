using System;
using System.Collections.Concurrent;
using Godot;
using GodotRL.Bridge;
using GodotRL.Observations;

namespace GodotRL.MultiProcess;

/// <summary>
/// Whether a scene holds a sensor that reads rendered pixels: a node with the sensor protocol whose C# type is marked
/// <see cref="RequiresRenderingAttribute"/>. Its workers then need rendering (<c>WorkerArgs.NeedsRendering</c>). Read
/// once, when the run's route is made; each type's mark is looked up once.
/// </summary>
internal static class RenderingSensors
{
    static readonly ConcurrentDictionary<Type, bool> Marked = new();

    public static bool In(Node root)
    {
        if (IsRenderingSensor(root)) return true;
        foreach (var child in root.GetChildren())
            if (In(child)) return true;
        return false;
    }

    static bool IsRenderingSensor(Node node) =>
        Marked.GetOrAdd(node.GetType(), static type => type.IsDefined(typeof(RequiresRenderingAttribute), inherit: true))
        && node.HasMethod(RLContract.Sensor.Write);
}
