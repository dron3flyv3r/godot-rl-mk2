using System;
using GodotRL.Teams;

namespace GodotRL.Bridge;

/// <summary>
/// The rows of one sink's agents deciding this tick: agent id, observation and mask in, action row out, and whether the
/// sink ends the agent's episode (<see cref="Interrupt"/>). Reused between ticks; grows by doubling, so a warm tick
/// allocates nothing.
/// </summary>
internal sealed class DecisionRows
{
    int[] _agents = new int[8];
    long[] _teams = new long[8];
    long[] _sides = new long[8];
    bool[] _interrupts = new bool[8];
    bool[] _heuristics = new bool[8];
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
    /// <summary>The team the agent plays for (instance id), or <see cref="TeamBoard.NoTeam"/>.</summary>
    public long TeamAt(int row) => _teams[row];
    /// <summary>The side the agent plays for: its team, or the agent itself without one (instance id).</summary>
    public long SideAt(int row) => _sides[row];
    public ReadOnlySpan<float> Observation(int row) => _observations.AsSpan(row * Shape.ObservationWidth, Shape.ObservationWidth);
    public ReadOnlySpan<byte> Mask(int row) => _masks.AsSpan(row * Shape.MaskWidth, Shape.MaskWidth);
    public Span<float> Action(int row) => _actions.AsSpan(row * Shape.ActionWidth, Shape.ActionWidth);
    /// <summary>Every row's action, row after row.</summary>
    public Span<float> Actions => _actions.AsSpan(0, Count * Shape.ActionWidth);

    /// <summary>The row's agent ends its episode at its next step as truncated (interrupted); its action still applies.</summary>
    public void Interrupt(int row) => _interrupts[row] = true;
    public bool Interrupts(int row) => _interrupts[row];

    /// <summary>The game's heuristic answers the row's decision; its action row is ignored.</summary>
    public void PlayHeuristic(int row) => _heuristics[row] = true;
    public bool PlaysHeuristic(int row) => _heuristics[row];

    public void Clear() => Count = 0;

    public void Add(int agent, ReadOnlySpan<float> observation, ReadOnlySpan<byte> mask, long team = TeamBoard.NoTeam, long self = 0)
    {
        if (Count == _agents.Length) Grow();
        _agents[Count] = agent;
        _teams[Count] = team;
        _sides[Count] = team == TeamBoard.NoTeam ? self : team;
        _interrupts[Count] = false;
        _heuristics[Count] = false;
        observation.CopyTo(_observations.AsSpan(Count * Shape.ObservationWidth));
        mask.CopyTo(_masks.AsSpan(Count * Shape.MaskWidth));
        _actions.AsSpan(Count * Shape.ActionWidth, Shape.ActionWidth).Clear();
        Count++;
    }

    void Grow()
    {
        Array.Resize(ref _agents, _agents.Length * 2);
        Array.Resize(ref _teams, _agents.Length);
        Array.Resize(ref _sides, _agents.Length);
        Array.Resize(ref _interrupts, _agents.Length);
        Array.Resize(ref _heuristics, _agents.Length);
        Array.Resize(ref _observations, _agents.Length * Shape.ObservationWidth);
        Array.Resize(ref _masks, _agents.Length * Shape.MaskWidth);
        Array.Resize(ref _actions, _agents.Length * Shape.ActionWidth);
    }
}
