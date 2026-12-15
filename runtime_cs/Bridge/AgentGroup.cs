using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// The agents of one language, ticked together: <see cref="AgentStepper.Tick"/> calls each group once per phase per
/// tick and never sees a single agent's tick. <see cref="GdStepperProxy"/> is the GDScript group; the C# agent twin
/// adds its own group as a new file. Agent indices in the buffers are the group's (<see cref="IAgent.GroupIndex"/>).
/// </summary>
internal interface IAgentGroup
{
    /// <summary>The group's agents by group index.</summary>
    IReadOnlyList<IAgent> Agents { get; }
    /// <summary>Phase 1: every agent closes its step; appends to <paramref name="into"/>.</summary>
    void CloseAll(ClosedSteps into);
    /// <summary>Phase 2a: begins and observes; locally decided agents act. Appends the externally decided ones.</summary>
    void BeginAll(DecisionRequests into);
    /// <summary>Phase 2b: action rows in agent units, in the order this group appended its decision requests.</summary>
    void ApplyActions(ReadOnlySpan<float> actions);
    /// <summary>Phase 2c: <c>_on_actions()</c>, step counts, max-steps truncation.</summary>
    void EndAll();
    /// <summary>Game metrics recorded since the last call; appends to <paramref name="into"/>.</summary>
    void TakeRecords(RecordedMetrics into);
}

/// <summary>
/// The steps that closed this tick, one entry per closed step, as typed columns. Owned by the stepper, cleared each
/// tick, capacity kept (no allocation after warm-up).
/// </summary>
internal sealed class ClosedSteps
{
    /// <summary>Group index of each closed step's agent.</summary>
    public List<int> Agents { get; } = new();
    public List<float> Rewards { get; } = new();
    public List<StepOutcome> Outcomes { get; } = new();
    /// <summary>One observation per ended step (terminated or truncated), in order; empty for continued steps.</summary>
    public List<float> FinalObservations { get; } = new();
    /// <summary>The episodes that ended with these steps.</summary>
    public List<EpisodeSummary> Episodes { get; } = new();

    public void Clear() => throw new NotImplementedException();
}

/// <summary>The externally decided agents that decide this tick: observations and masks concatenated in agent order.</summary>
internal sealed class DecisionRequests
{
    public List<int> Agents { get; } = new();
    public List<float> Observations { get; } = new();
    public List<byte> Masks { get; } = new();
    /// <summary>Each agent's draw stage (<c>StageRef.Index</c>) and table version (wire form).</summary>
    public List<int> Stages { get; } = new();
    public List<int> TableVersions { get; } = new();

    public void Clear() => throw new NotImplementedException();
}

/// <summary>Game metrics recorded since the last call, with the recording agent and its draw's table version.</summary>
internal sealed class RecordedMetrics
{
    public List<int> Agents { get; } = new();
    /// <summary>Resolved once per name through <c>KeyIndex.ResolveMetric</c>.</summary>
    public List<Metric> Metrics { get; } = new();
    public List<float> Values { get; } = new();
    public List<int> TableVersions { get; } = new();

    public void Clear() => throw new NotImplementedException();
}
