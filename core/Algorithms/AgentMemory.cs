using System;
using System.Collections.Generic;
using GodotRL.State;

namespace GodotRL.Algorithms;

/// <summary>Each agent's recurrent state between its decisions (zeros for an agent not seen yet); saved by agent id.</summary>
internal sealed class AgentMemory(int size) : IStateful
{
    readonly Dictionary<int, float[]> _states = new();

    public int Size { get; } = size;

    public void CopyTo(int agent, Span<float> into)
    {
        if (_states.TryGetValue(agent, out var state)) state.CopyTo(into);
        else into.Clear();
    }

    public void Set(int agent, ReadOnlySpan<float> state)
    {
        if (!_states.TryGetValue(agent, out var stored)) _states[agent] = stored = new float[Size];
        state.CopyTo(stored);
    }

    public void Forget(int agent) => _states.Remove(agent);

    public void Save(StateWriter w)
    {
        var agents = new int[_states.Count];
        _states.Keys.CopyTo(agents, 0);
        Array.Sort(agents);
        var values = new float[agents.Length * Size];
        for (int i = 0; i < agents.Length; i++) _states[agents[i]].CopyTo(values, i * Size);
        w.Ints("agents", agents);
        w.Floats("states", values);
    }

    public void Load(StateReader r)
    {
        var agents = r.Ints("agents");
        var values = r.Floats("states");
        if (values.Length != agents.Length * Size)
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, "memory", $"{values.Length} state values are saved for {agents.Length} agents of {Size}.");
            return;
        }
        _states.Clear();
        for (int i = 0; i < agents.Length; i++) Set(agents[i], values.Slice(i * Size, Size));
    }
}
