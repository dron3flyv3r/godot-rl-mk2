using System;
using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// The agents of one language, ticked together: <see cref="AgentStepper.Tick"/> calls each group once per phase per
/// tick and never sees a single agent's tick. <see cref="GdStepperProxy"/> is the GDScript group; the C# agent twin
/// adds its own group as a new file. Agent indices in the buffers are the group's (<see cref="IAgent.GroupIndex"/>):
/// the groups append to one shared buffer in turn, and the stepper notes the span each group appended (the counts
/// before and after its call), so every entry is read against the group that wrote it.
/// </summary>
internal interface IAgentGroup
{
    /// <summary>The group's live agents.</summary>
    IReadOnlyList<IAgent> Agents { get; }
    /// <summary>The agent with this group index; null when it left.</summary>
    IAgent? AgentAt(int groupIndex);
    /// <summary>Phase 1: every agent closes its step; appends the external agents' closed steps to <paramref name="into"/>.</summary>
    void CloseAll(ClosedSteps into);
    /// <summary>Phase 2a: begins and observes; locally decided agents act. Appends the externally decided ones.</summary>
    void BeginAll(DecisionRequests into);
    /// <summary>Phase 2b: action rows in agent units, in the order this group appended its decision requests.</summary>
    void ApplyActions(ReadOnlySpan<float> actions);
    /// <summary>Phase 2c: <c>_on_actions()</c> and step counts.</summary>
    void EndAll();
    /// <summary>Game metrics recorded since the last call; appends to <paramref name="into"/>.</summary>
    void TakeRecords(RecordedMetrics into);
}

/// <summary>
/// The live agent groups the Academy reads its agents from: the GDScript group when a GDScript agent exists
/// (<see cref="GdStepperProxy.Find"/>) and every group that joined. Another language's group (the C# agent twin's)
/// joins when its first agent enters the tree and leaves when its last one exits, so finding its agents needs no
/// edit to the Academy.
/// </summary>
internal static class AgentGroups
{
    static readonly List<IAgentGroup> s_joined = new();
    static readonly List<IAgentGroup> s_live = new();

    /// <summary>The GDScript group first (when one exists), then the joined groups in join order. Reused list.</summary>
    public static IReadOnlyList<IAgentGroup> Live
    {
        get
        {
            s_live.Clear();
            if (GdStepperProxy.Find() is { } gd) s_live.Add(gd);
            s_live.AddRange(s_joined);
            return s_live;
        }
    }

    public static void Join(IAgentGroup group)
    {
        if (!s_joined.Contains(group)) s_joined.Add(group);
    }

    public static void Leave(IAgentGroup group) => s_joined.Remove(group);
}

/// <summary>
/// The steps that closed this tick, one entry per closed step, as typed columns. Owned by the stepper, cleared each
/// tick, capacity kept (no allocation after warm-up).
/// </summary>
internal sealed class ClosedSteps
{
    SourceTotal[] _sources = new SourceTotal[16];
    int _sourceCount;

    /// <summary>Group index of each closed step's agent.</summary>
    public List<int> Agents { get; } = new();
    public List<float> Rewards { get; } = new();
    public List<StepOutcome> Outcomes { get; } = new();
    /// <summary>One observation per ended step (terminated or truncated), in order; empty for continued steps.</summary>
    public List<float> FinalObservations { get; } = new();
    /// <summary>The episodes that ended with these steps; <c>Agent</c> is the group index.</summary>
    public List<EpisodeSummary> Episodes { get; } = new();

    /// <summary>An ended episode whose source totals live in this buffer until the next <see cref="Clear"/>.</summary>
    public void AddEpisode(int agent, float reward, int length, EpisodeResult result, StageRef stage, TableVersion version,
        ReadOnlySpan<SourceTotal> sources)
    {
        if (_sourceCount + sources.Length > _sources.Length)
            Array.Resize(ref _sources, Math.Max(_sources.Length * 2, _sourceCount + sources.Length));
        sources.CopyTo(_sources.AsSpan(_sourceCount));
        var totals = new ReadOnlyMemory<SourceTotal>(_sources, _sourceCount, sources.Length);
        _sourceCount += sources.Length;
        Episodes.Add(new EpisodeSummary(agent, reward, length, result, stage, version, totals));
    }

    public void Clear()
    {
        Agents.Clear();
        Rewards.Clear();
        Outcomes.Clear();
        FinalObservations.Clear();
        Episodes.Clear();
        _sourceCount = 0;
    }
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

    public void Clear()
    {
        Agents.Clear();
        Observations.Clear();
        Masks.Clear();
        Stages.Clear();
        TableVersions.Clear();
    }
}

/// <summary>Game metrics recorded since the last call, with the recording agent and its draw's table version.</summary>
internal sealed class RecordedMetrics
{
    public List<int> Agents { get; } = new();
    /// <summary>Resolved once per name through <c>KeyIndex.ResolveMetric</c>.</summary>
    public List<Metric> Metrics { get; } = new();
    public List<float> Values { get; } = new();
    public List<int> TableVersions { get; } = new();

    public void Clear()
    {
        Agents.Clear();
        Metrics.Clear();
        Values.Clear();
        TableVersions.Clear();
    }
}
