using System.Text.Json;
using GodotRL.Diagnostics;

namespace GodotRL.Models;

/// <summary>
/// What a model was trained under that changes how it must be played, written under <c>"training"</c> in the header.
/// A model trained at decision period 4 and 60 physics ticks per second expects a decision 15 times a second.
/// </summary>
public sealed record TrainingConditions
{
    public TrainingConditions(int decisionPeriod, bool repeatActions, int physicsTicksPerSecond)
    {
        if (decisionPeriod < 1) throw new System.ArgumentOutOfRangeException(nameof(decisionPeriod), "A decision period is at least 1.");
        if (physicsTicksPerSecond < 1)
            throw new System.ArgumentOutOfRangeException(nameof(physicsTicksPerSecond), "A physics tick rate is at least 1 per second.");
        DecisionPeriod = decisionPeriod;
        RepeatActions = repeatActions;
        PhysicsTicksPerSecond = physicsTicksPerSecond;
    }

    /// <summary>Physics ticks between two decisions.</summary>
    public int DecisionPeriod { get; }
    /// <summary>Whether the agents repeated their last action on the ticks between decisions.</summary>
    public bool RepeatActions { get; }
    public int PhysicsTicksPerSecond { get; }
    public float DecisionsPerSecond => (float)PhysicsTicksPerSecond / DecisionPeriod;

    internal void WriteJson(Utf8JsonWriter writer)
    {
        writer.WriteNumber("decision_period", DecisionPeriod);
        writer.WriteBoolean("repeat_actions", RepeatActions);
        writer.WriteNumber("physics_ticks_per_second", PhysicsTicksPerSecond);
    }

    internal static TrainingConditions Read(HeaderJson data)
    {
        int period = data.Whole("decision_period");
        if (period < 1) throw HeaderJson.Bad(data.Path + ".decision_period", "A decision period is at least 1.");
        int ticks = data.Whole("physics_ticks_per_second");
        if (ticks < 1) throw HeaderJson.Bad(data.Path + ".physics_ticks_per_second", "A physics tick rate is at least 1 per second.");
        var repeat = data.Value("repeat_actions");
        if (repeat.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw HeaderJson.Bad(data.Path + ".repeat_actions", "repeat_actions is true or false.");
        return new TrainingConditions(period, repeat.GetBoolean(), ticks);
    }
}
