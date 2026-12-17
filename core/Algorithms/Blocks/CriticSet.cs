using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Policies;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.Algorithms;

/// <summary>
/// N critic heads of the policy (SAC's twin Q: <c>Std.Heads.Q</c> and <c>Sac.Q2</c>), each one value per row, and
/// optionally their targets: a <see cref="AlgorithmSetup.PolicyCopy"/> of the policy whose critic parameters follow
/// the policy's by a <see cref="TargetUpdate"/>. Each evaluation is one forward over the critic heads only
/// (<see cref="PolicyInput.Heads"/>), so the actor is not computed. Saved: the count of target updates (the policy
/// and its copy are saved where they are registered).
/// </summary>
public sealed class CriticSet : IStateful
{
    public static readonly DiagnosticCode NotACritic = new("algorithm.not_a_critic", Severity.Error,
        "A critic set was given heads that are not critics.",
        "Give the critic set critic heads computed in the critic branch (in code that extends GodotRL).");
    public static readonly DiagnosticCode NoTargets = new("algorithm.no_targets", Severity.Error,
        "A critic set made without a target update was asked for its targets.",
        "Make the critic set with a TargetUpdate (in code that extends GodotRL).");

    readonly PolicyModel _policy;
    readonly Head[] _heads;
    readonly Tensor[] _values;
    readonly int _observationSize;
    readonly int _actionSize;
    readonly TargetUpdate? _update;
    readonly CriticSet? _target;
    long _updates;

    /// <summary>
    /// Critics over <paramref name="heads"/> of <c>setup.Policy</c> (each declared, of size 1, in the critic branch),
    /// registered in <c>setup.State</c> as <paramref name="stableName"/>; with <paramref name="targets"/>, their
    /// target copy is registered as <c>&lt;stableName&gt;_target</c>.
    /// </summary>
    public CriticSet(AlgorithmSetup setup, string stableName, IReadOnlyList<Head> heads, TargetUpdate? targets = null)
        : this(Checked(setup, heads), heads)
    {
        if (Parameters.Count == 0)
            throw DiagnosticException.Of(NotACritic, stableName,
                "The policy has no critic parameters: its critic heads must be computed in critic branches (a template network tags them).");
        if (targets is not null)
        {
            _update = targets;
            _target = new CriticSet(setup.PolicyCopy(stableName + "_target"), heads);
        }
        setup.State.Add(stableName, this);
    }

    CriticSet(PolicyModel policy, IReadOnlyList<Head> heads)
    {
        _policy = policy;
        _heads = [.. heads];
        _values = new Tensor[_heads.Length];
        _observationSize = policy.Observations.TotalSize;
        _actionSize = policy.Actions.ValueSize;
        Parameters = policy.ParametersOf(BranchGroup.Critic);
    }

    public int Count => _heads.Length;
    public IReadOnlyList<Head> Heads => _heads;
    /// <summary>The parameters of the policy's critic branches: what a critic optimizer steps (a target's are not trainable).</summary>
    public IReadOnlyList<Tensor> Parameters { get; }
    public bool HasTargets => _target is not null;

    /// <summary>The target critics, read the same way; throws when the set has none.</summary>
    public CriticSet Target =>
        _target ?? throw DiagnosticException.Of(NoTargets, "targets", "This critic set was made without a TargetUpdate, so it has no targets.");

    /// <summary>
    /// Each critic's values [rows] at <paramref name="observations"/> [rows, observation size] and
    /// <paramref name="actions"/> [rows, action values], in head order. The list is reused: read it before the next call.
    /// </summary>
    public IReadOnlyList<Tensor> Each(Tensor observations, Tensor actions)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(actions);
        int rows = observations.SizeOf(0);
        var output = _policy.Forward(new PolicyInput(observations.Reshape(rows, _observationSize), actions.Reshape(rows, _actionSize),
                                                     Heads: _heads), ForwardContext.Updating());
        for (int i = 0; i < _heads.Length; i++) _values[i] = output[_heads[i]].Reshape(rows);
        return _values;
    }

    /// <summary><see cref="Each(Tensor, Tensor)"/> at the batch's stored observations.</summary>
    public IReadOnlyList<Tensor> Each(LossBatch batch, Tensor actions)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return Each(batch.Get(Std.Columns.Observation), actions);
    }

    /// <summary>The elementwise minimum over the critics, [rows] (clipped double Q).</summary>
    public Tensor Min(Tensor observations, Tensor actions)
    {
        var values = Each(observations, actions);
        var min = values[0];
        for (int i = 1; i < values.Count; i++) min = min.Minimum(values[i]);
        return min;
    }

    public Tensor Min(LossBatch batch, Tensor actions)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return Min(batch.Get(Std.Columns.Observation), actions);
    }

    /// <summary>The mean over the critics, [rows].</summary>
    public Tensor Mean(Tensor observations, Tensor actions)
    {
        var values = Each(observations, actions);
        var sum = values[0];
        for (int i = 1; i < values.Count; i++) sum = sum + values[i];
        return values.Count == 1 ? sum : sum * (1f / values.Count);
    }

    /// <summary>
    /// One step of the targets toward the critics: <c>target ← (1 − w) · target + w · online</c> for every critic
    /// parameter, <c>w</c> from the <see cref="TargetUpdate"/> (an exact copy at 1).
    /// </summary>
    public void UpdateTargets()
    {
        if (_target is null || _update is null)
            throw DiagnosticException.Of(NoTargets, "targets", "This critic set was made without a TargetUpdate, so it has no targets.");
        float weight = _update.Weight(++_updates);
        if (weight <= 0f) return;
        var online = Parameters;
        var target = _target.Parameters;
        for (int p = 0; p < online.Count; p++)
        {
            if (weight >= 1f)
            {
                target[p].CopyFrom(online[p]);
                continue;
            }
            var from = online[p].Read();
            using var write = target[p].OpenWrite();
            var to = write.Values;
            for (int i = 0; i < to.Length; i++) to[i] = to[i] * (1f - weight) + from[i] * weight;
        }
    }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Long("target_updates", _updates);
    }

    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        _updates = r.Long("target_updates");
    }

    static PolicyModel Checked(AlgorithmSetup setup, IReadOnlyList<Head> heads)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(heads);
        var policy = setup.Policy;
        if (heads.Count == 0) throw DiagnosticException.Of(NotACritic, "heads", "A critic set needs at least one head.");
        foreach (var head in heads)
        {
            if (head.Size != 1 || head.Branch != BranchGroup.Critic)
                throw DiagnosticException.Of(NotACritic, head.Name, $"'{head.Name}' is not a critic head: a critic gives one value per row in the critic branch.");
            if (!Declares(policy, head))
                throw DiagnosticException.Of(NotACritic, head.Name, $"The policy does not compute the head '{head.Name}'; declare it in the algorithm's traits.");
        }
        return policy;
    }

    static bool Declares(PolicyModel policy, Head head)
    {
        foreach (var declared in policy.Heads)
            if (declared.Equals(head)) return true;
        return false;
    }
}
