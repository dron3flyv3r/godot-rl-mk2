using System.Text.Json;
using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>
/// What a session trains, written as the <c>shape</c> section: the observation's size, the action branches and their
/// sizes, and the conditions its agents decide under (decision period, repeated actions, physics tick rate) when known.
/// Every session describes it.
/// </summary>
public sealed class RunShape(TrainerContext context) : IRunSection
{
    public const string Section = "shape";

    /// <summary>The keys of the <c>shape</c> section; a key whose value is unknown is left out.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_shape.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunShape.Section, ObservationSize = "observation_size", ActionBranches = "action_branches",
            ActionSizes = "action_sizes", DecisionPeriod = "decision_period", RepeatActions = "repeat_actions",
            PhysicsTicksPerSecond = "physics_ticks_per_second", OnRequest = "on_request";
    }

    public static readonly RunSectionKey SectionKey = new(Section);

    public RunSectionKey Key => SectionKey;

    public void Write(Utf8JsonWriter json)
    {
        json.WriteNumber(Keys.ObservationSize, context.Observation.TotalSize);
        json.WriteNumber(Keys.ActionBranches, context.Actions.Branches.Count);
        json.WriteStartArray(Keys.ActionSizes);
        foreach (var branch in context.Actions.Branches) json.WriteNumberValue(branch.Size);
        json.WriteEndArray();
        if (context.Conditions is not { } conditions) return;
        json.WriteNumber(Keys.DecisionPeriod, conditions.DecisionPeriod);
        json.WriteBoolean(Keys.RepeatActions, conditions.RepeatActions);
        json.WriteNumber(Keys.PhysicsTicksPerSecond, conditions.PhysicsTicksPerSecond);
        json.WriteBoolean(Keys.OnRequest, conditions.OnRequest);
    }
}
