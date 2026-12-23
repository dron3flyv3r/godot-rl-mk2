using System;
using System.Collections.Generic;
using GodotRL.NN.Graphs;
using GodotRL.Optim;
using GodotRL.Policies;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>
/// Holds every weight the policy's output depends on for a number of updates, while the rest (the value estimate) learns:
/// a policy that was trained before is not ruined by the first guesses of a fresh value estimate. A held weight gets no
/// gradient, so no optimizer moves it. In a network whose value head shares layers with the policy, only that head learns.
/// </summary>
public sealed class HeldWeights : IStateful
{
    readonly HashSet<Tensor> _held = new(ReferenceEqualityComparer.Instance);

    internal HeldWeights(PolicyModel policy, int updates)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(updates);
        UpdatesLeft = updates;
        if (policy is not GraphPolicy { Graph: var acting } graph) return;
        foreach (var (path, tensor) in graph.Network.NamedTensors())
            if (acting.FindNode(path[..path.IndexOf('.')]) is not null) _held.Add(tensor);
    }

    internal void Add(IEnumerable<Tensor> tensors) => _held.UnionWith(tensors);

    /// <summary>The updates the weights are still held for; 0: everything trains.</summary>
    public int UpdatesLeft { get; private set; }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("updates_left", UpdatesLeft);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        UpdatesLeft = (int)r.Long("updates_left");
    }

    internal void DropGradients(Optimizer optimizer)
    {
        if (UpdatesLeft == 0) return;
        foreach (var parameter in optimizer.Parameters)
            if (_held.Contains(parameter)) parameter.ZeroGrad();
    }

    /// <summary>
    /// Counts an update. After the last one every optimizer starts over: its step count ran on while the held weights stood
    /// still, and their first steps would be several times too large.
    /// </summary>
    internal void AfterUpdate(IReadOnlyList<OptimizerEntry> optimizers)
    {
        if (UpdatesLeft == 0 || --UpdatesLeft > 0) return;
        foreach (var entry in optimizers) entry.Optimizer.Restart();
    }
}
