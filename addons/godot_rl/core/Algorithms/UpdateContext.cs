using System;
using System.Collections.Generic;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Optim;
using GodotRL.Seeding;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>One update's helpers.</summary>
public sealed class UpdateContext
{
    readonly AlgorithmHost _host;
    readonly MetricFrame _frame;
    readonly TensorArena _arena;
    readonly LossBatch _batch;
    readonly List<(Metric Metric, float Value)> _pending = new();

    internal UpdateContext(AlgorithmHost host, Rng rng, MetricFrame frame, TensorArena arena)
    {
        _host = host;
        Rng = rng;
        _frame = frame;
        _arena = arena;
        _batch = new LossBatch(host);
    }

    /// <summary>The update stream: minibatch order and any sampling an update does.</summary>
    public Rng Rng { get; }
    public TrainingClock Clock => _host.Clock;
    /// <summary>The metric whose value ended the update early (PPO's <c>ApproxKl</c>); null while it runs to the end.</summary>
    public Metric? StoppedBy { get; private set; }
    public bool Stopped => StoppedBy is not null;

    /// <summary>One reused lazy batch per plan the sampler yields, each in its own arena scope.</summary>
    public IEnumerable<LossBatch> Batches<TStore>(TStore store, ISampler<TStore> sampler) where TStore : ExperienceStore
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(sampler);
        foreach (var plan in sampler.Batches(store, Rng))
        {
            if (Stopped) yield break;
            using (_arena.Begin())
            {
                _pending.Clear();
                _batch.Reset(store.Steps, plan);
                yield return _batch;
            }
        }
    }

    /// <summary>
    /// Zero, backward, clip, step (weights held at the start of a run from a model stay: <see cref="HeldWeights"/>); records the gradient norm. The learning rate: an optimizer made by
    /// <see cref="AlgorithmSetup.Optimizer"/> follows its schedule, or its slot's knob; any
    /// other optimizer (a transform's own <c>new Adam(...)</c>) keeps its own settings and schedule, and records no gradient norm.
    /// </summary>
    public void Step(Tensor loss, Optimizer optimizer)
    {
        ArgumentNullException.ThrowIfNull(loss);
        ArgumentNullException.ThrowIfNull(optimizer);
        var entry = _host.EntryOf(optimizer);
        if (entry is not null) optimizer.LearningRate = entry.LearningRateAt(Clock);
        optimizer.ZeroGrad();
        loss.Backward();
        _host.Held.DropGradients(optimizer);
        float norm = GradClip.ClipGradNorm(optimizer.Parameters, entry?.Config.MaxGradNorm ?? float.PositiveInfinity);
        optimizer.Step();
        if (entry is not null) _frame.Record(entry.Slot.GradNorm, norm);
        CommitPending();
    }

    /// <summary>A knob's value, frozen at the start of the update.</summary>
    public T Value<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => _host.Knobs.Get(knob).Value;
    public void Record(Metric metric, float value) => _frame.Record(metric, value);
    public void Record(Metric metric, Tensor value) => _frame.Record(metric, value);

    /// <summary>Ends the update early (PPO's KL stop): <see cref="Batches{TStore}"/> yields nothing more.</summary>
    public void Stop(Metric because)
    {
        ArgumentNullException.ThrowIfNull(because);
        StoppedBy = because;
    }

    /// <summary>Starts an update at <paramref name="clock"/>.</summary>
    internal void Begin(in TrainingClock clock)
    {
        _host.Clock = clock;
        StoppedBy = null;
        _pending.Clear();
    }

    /// <summary>A loss term's value, kept once its batch's step runs.</summary>
    internal void RecordPending(Metric metric, float value) => _pending.Add((metric, value));
    internal void DiscardPending() => _pending.Clear();

    void CommitPending()
    {
        foreach (var (metric, value) in _pending) _frame.Record(metric, value);
        _pending.Clear();
    }
}
