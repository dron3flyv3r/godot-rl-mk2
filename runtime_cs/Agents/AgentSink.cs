using System;
using System.Collections.Generic;
using GodotRL.Actions;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Observations;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Where a claimed agent's steps go: decisions, closed steps, ended episodes and game metrics of one behavior (its
/// training session, <c>SessionSink</c>). Agent ids are the sink's own, handed out by the stepper when it claims an
/// agent (<see cref="AgentStepper.Claim"/>).
/// </summary>
internal interface IAgentSink
{
    /// <summary>A step of <paramref name="agent"/> closed; <paramref name="finalObservation"/> is empty for a continued step.</summary>
    void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation);
    /// <summary>The close phase is over: every step of this tick was handed to <see cref="StepClosed"/>.</summary>
    void ClosePhaseDone();
    /// <summary><c>Agent</c> is the sink's agent id.</summary>
    void EpisodeEnded(in EpisodeSummary episode);
    /// <summary>Writes an action row (agent units) for every row.</summary>
    void Decide(DecisionRows rows);
    void Record(Metric metric, float value, TableVersion version);
    /// <summary>The agent left; its id may be handed out again.</summary>
    void Departed(int agent);
}

/// <summary>
/// The rows of one sink's agents deciding this tick: agent id, observation and mask in, action row out. Reused
/// between ticks; grows by doubling, so a warm tick allocates nothing.
/// </summary>
internal sealed class DecisionRows
{
    int[] _agents = new int[8];
    float[] _observations;
    byte[] _masks;
    float[] _actions;

    public DecisionRows(AgentShape shape)
    {
        Shape = shape;
        _observations = new float[_agents.Length * shape.ObservationWidth];
        _masks = new byte[_agents.Length * shape.MaskWidth];
        _actions = new float[_agents.Length * shape.ActionWidth];
    }

    public AgentShape Shape { get; }
    public int Count { get; private set; }

    public int AgentAt(int row) => _agents[row];
    public ReadOnlySpan<float> Observation(int row) => _observations.AsSpan(row * Shape.ObservationWidth, Shape.ObservationWidth);
    public ReadOnlySpan<byte> Mask(int row) => _masks.AsSpan(row * Shape.MaskWidth, Shape.MaskWidth);
    public Span<float> Action(int row) => _actions.AsSpan(row * Shape.ActionWidth, Shape.ActionWidth);
    /// <summary>Every row's action, row after row.</summary>
    public Span<float> Actions => _actions.AsSpan(0, Count * Shape.ActionWidth);

    public void Clear() => Count = 0;

    public void Add(int agent, ReadOnlySpan<float> observation, ReadOnlySpan<byte> mask)
    {
        if (Count == _agents.Length) Grow();
        _agents[Count] = agent;
        observation.CopyTo(_observations.AsSpan(Count * Shape.ObservationWidth));
        mask.CopyTo(_masks.AsSpan(Count * Shape.MaskWidth));
        _actions.AsSpan(Count * Shape.ActionWidth, Shape.ActionWidth).Clear();
        Count++;
    }

    void Grow()
    {
        Array.Resize(ref _agents, _agents.Length * 2);
        Array.Resize(ref _observations, _agents.Length * Shape.ObservationWidth);
        Array.Resize(ref _masks, _agents.Length * Shape.MaskWidth);
        Array.Resize(ref _actions, _agents.Length * Shape.ActionWidth);
    }
}

/// <summary>
/// Widths of an agent's rows: observation floats, mask bytes (one per choice of each discrete branch) and action
/// values in agent units (one per discrete branch, the size of each continuous one).
/// </summary>
internal readonly record struct AgentShape(int ObservationWidth, int MaskWidth, int ActionWidth)
{
    public static AgentShape Of(ObservationSpec observation, ActionSpec actions)
    {
        int mask = 0, values = 0;
        foreach (var branch in actions.Branches)
        {
            bool discrete = branch.Kind == ActionBranchKind.Discrete;
            mask += discrete ? branch.Size : 0;
            values += discrete ? 1 : branch.Size;
        }
        return new AgentShape(observation.TotalSize, mask, values);
    }
}
