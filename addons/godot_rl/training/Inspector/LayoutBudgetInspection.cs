using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Algorithms;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Distributed.Calibration;

namespace GodotRL;

/// <summary>
/// The update budget the next run of a scene calibrates under (<see cref="CalibrationBudget"/>), as far as the editor can
/// tell before a run: from the algorithm configs of the behaviors that train and the node's Allow Larger Updates, as the
/// learner's route and the calibrating layout source compute it. The editor compares it with a cached layout's budget, so
/// it does not show a layout the next run would measure again. Loaded by the editor's GDScript by its script path
/// (<see cref="Bridge"/>), like <see cref="ConfigInspection"/>.
/// <para>An Auto step floor is the algorithm's own number (<see cref="IStepFloor"/>), which exists only once a trainer
/// does: the answer then leaves the floor out, and with more than one behavior that bounds the update it also leaves out
/// Steps per update, since which behavior is the strictest depends on those floors.</para>
/// </summary>
public partial class LayoutBudgetInspection : RefCounted
{
    /// <summary>How the editor reaches this type: its script and its method.</summary>
    [GdMirror("res://addons/godot_rl/editor/launcher/scene_layout.gd", Member = "RLBridge")]
    public static class Bridge
    {
        public const string Script = "res://addons/godot_rl/training/Inspector/LayoutBudgetInspection.cs";
        public const string Method = nameof(Budget);
    }

    /// <summary>
    /// The budget's known parts, under the cache's own names (<see cref="LayoutCache.Keys.StepsPerUpdate"/>,
    /// <see cref="LayoutCache.Keys.Floor"/>, <see cref="LayoutCache.Keys.AllowLarger"/>); a part the editor cannot know
    /// is left out. <paramref name="algorithms"/> holds the config each training behavior uses (an <c>RLAlgorithmConfig</c>).
    /// </summary>
    public Godot.Collections.Dictionary Budget(Godot.Collections.Array<Resource> algorithms, bool allowLargerUpdates)
    {
        ArgumentNullException.ThrowIfNull(algorithms);
        var known = new List<CalibrationBudget>();
        var autoFloors = new List<int>();
        foreach (var resource in algorithms)
        {
            if (resource is not IConfigLeaf<AlgorithmConfig> leaf || leaf.ToCore(new DiagnosticList()) is not OnPolicyConfig config) continue;
            if (config.Floor.Mode == StepFloorMode.Auto && HasOwnFloor(config)) autoFloors.Add(config.StepsPerUpdate);
            else if (config.Floor.Resolve(null) is var floor and > 0) known.Add(new CalibrationBudget(config.StepsPerUpdate, floor, AllowLargerUpdates: false));
        }
        if (autoFloors.Count == 0)
        {
            var strictest = CalibrationBudget.Strictest(known);
            return Answer(strictest.StepsPerUpdate, strictest.FloorPerAgent, strictest.AllowLargerUpdates || allowLargerUpdates);
        }
        return known.Count == 0 && autoFloors.Count == 1
            ? Answer(autoFloors[0], null, allowLargerUpdates)
            : Answer(null, null, allowLargerUpdates);
    }

    /// <summary>
    /// Whether the config's algorithm gives a floor of its own when the floor is Auto; one without it has none, and a config
    /// no algorithm takes trains nothing (the scene check says so).
    /// </summary>
    static bool HasOwnFloor(OnPolicyConfig config)
    {
        try { return typeof(IStepFloor).IsAssignableFrom(AlgorithmKind.For(config).AlgorithmType); }
        catch (DiagnosticException) { return false; }
    }

    static Godot.Collections.Dictionary Answer(int? stepsPerUpdate, int? floor, bool allowLarger)
    {
        var answer = new Godot.Collections.Dictionary { [LayoutCache.Keys.AllowLarger] = allowLarger };
        if (stepsPerUpdate is { } steps) answer[LayoutCache.Keys.StepsPerUpdate] = steps;
        if (floor is { } perAgent) answer[LayoutCache.Keys.Floor] = perAgent;
        return answer;
    }
}
