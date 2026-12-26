using System.Linq;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Discovery;

namespace GodotRL.Training.Session;

/// <summary>
/// What a session trains, written as the <c>shape</c> section: the observation's size, the action branches and their
/// sizes, how many of their values are continuous, and the conditions its agents decide under (decision period, repeated actions, physics tick rate) when known.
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
            ActionSizes = "action_sizes", ContinuousActions = "continuous_actions", DecisionPeriod = "decision_period", RepeatActions = "repeat_actions",
            PhysicsTicksPerSecond = "physics_ticks_per_second", OnRequest = "on_request";
    }

    /// <summary>How many continuous values the agents choose; null for a run that does not say.</summary>
    public static int? ContinuousActionsIn(JsonElement runJson) =>
        runJson.TryGetProperty(Section, out var shape) && shape.ValueKind == JsonValueKind.Object
        && shape.TryGetProperty(Keys.ContinuousActions, out var count) && count.TryGetInt32(out int found) ? found : null;

    public static readonly RunSectionKey SectionKey = new(Section);

    public RunSectionKey Key => SectionKey;

    public void Write(Utf8JsonWriter json)
    {
        json.WriteNumber(Keys.ObservationSize, context.Observation.TotalSize);
        json.WriteNumber(Keys.ActionBranches, context.Actions.Branches.Count);
        json.WriteStartArray(Keys.ActionSizes);
        foreach (var branch in context.Actions.Branches) json.WriteNumberValue(branch.Size);
        json.WriteEndArray();
        json.WriteNumber(Keys.ContinuousActions, context.Actions.Branches.Where(branch => branch.Kind == ActionBranchKind.Continuous).Sum(branch => branch.Size));
        if (context.Conditions is not { } conditions) return;
        json.WriteNumber(Keys.DecisionPeriod, conditions.DecisionPeriod);
        json.WriteBoolean(Keys.RepeatActions, conditions.RepeatActions);
        json.WriteNumber(Keys.PhysicsTicksPerSecond, conditions.PhysicsTicksPerSecond);
        json.WriteBoolean(Keys.OnRequest, conditions.OnRequest);
    }
}
