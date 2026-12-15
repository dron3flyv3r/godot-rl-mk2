using System;
using System.Collections.Generic;
using GodotRL.Algorithms;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.Observations;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.Data;

/// <summary>
/// Nodes a transform adds in front of one observation input of the exported graph (normalizer: constant, binary, map
/// clamp). The nodes read the input by its graph input id (the observation key's name); <see cref="Weights"/> holds
/// the values of their parameters (a constant's <c>ConstantLayer.Value</c>). Export reports a weight for a node
/// outside the fragment, a parameter the node's layer does not have, and a parameter left without values.
/// </summary>
public sealed record GraphFragment(IReadOnlyList<GraphNode> Nodes, string Output, IReadOnlyList<FragmentWeight>? Weights = null);

/// <summary>The values of one parameter of one fragment node.</summary>
public sealed record FragmentWeight(GraphNode Node, ParamSpec Param, float[] Values);

/// <summary>
/// What a transform is set up with. <see cref="Role"/> says whether <c>OnUpdate</c> can ever run here. A transform
/// that records metrics keeps this object (or its <see cref="Record"/> method) from <c>Setup</c>.
/// </summary>
public sealed class TransformSetup
{
    readonly Action<Metric, float> _record;

    public TransformSetup(ObservationSpec observation, StepSpec steps, Device device, Rng rng, ProcessRole role,
                          StateTree state, DiagnosticList diagnostics, Action<Metric, float> record)
    {
        Observation = observation;
        Steps = steps;
        Device = device;
        Rng = rng;
        Role = role;
        State = state;
        Diagnostics = diagnostics;
        _record = record;
    }

    public ObservationSpec Observation { get; }
    /// <summary>Frozen: the columns every transform and the algorithm declared.</summary>
    public StepSpec Steps { get; }
    public Device Device { get; }
    /// <summary>The transform's own stream (<c>transforms/&lt;index&gt;</c>).</summary>
    public Rng Rng { get; }
    public ProcessRole Role { get; }
    /// <summary>Where a transform registers learned parts (an RND predictor and its optimizer).</summary>
    public StateTree State { get; }
    public DiagnosticList Diagnostics { get; }

    /// <summary>Reaches the session's metric frame (<c>lab.rnd/bonus</c>); valid for the trainer's lifetime.</summary>
    public void Record(Metric metric, float value) => _record(metric, value);
}

/// <summary>
/// An ordered step between decisions and storage: reward shaping, intrinsic rewards, observation changes.
/// Runs where steps close (local trainer or worker); <see cref="OnUpdate"/> runs on the learner only. A transform
/// with state implements <see cref="IStateful"/> and is saved as <c>transforms/&lt;index&gt;</c>.
/// </summary>
public abstract class StepTransform
{
    /// <summary>Adds its own columns (and <c>Std.Columns.NextObservation</c> if it reads it) before the spec freezes.</summary>
    public virtual void Declare(StepSpec spec) { }
    public virtual void Setup(TransformSetup setup) { }
    /// <summary>The steps that closed this tick; may change <c>Reward</c> and its own columns in place.</summary>
    public virtual void OnSteps(StepTable steps) { }
    /// <summary>Learner only, once per update, with the steps added since the last one: train own parts.</summary>
    public virtual void OnUpdate(StepTable steps, UpdateContext ctx) { }
}

/// <summary>
/// A transform that changes observations. It must export what it does as a graph fragment, so a change the
/// exported model could not reproduce cannot be written.
/// </summary>
public abstract class ObservationTransform : StepTransform
{
    /// <summary>In place, on the decision rows' <paramref name="column"/> (Observation, then FinalObservation).</summary>
    public abstract void Observe(StepTable decisions, StepColumn<float> column);
    public abstract GraphFragment ExportObservation(ObservationSpec spec, ObservationKey input);
}

/// <summary>Welford running mean and variance, mergeable across processes.</summary>
public sealed class RunningMeanStd : IStateful, ISyncedStatistic
{
    public RunningMeanStd(int size) => throw new NotImplementedException();
    public int Size => throw new NotImplementedException();
    public double Count => throw new NotImplementedException();
    public ReadOnlySpan<double> Mean => throw new NotImplementedException();
    public ReadOnlySpan<double> Variance => throw new NotImplementedException();
    public void Update(ReadOnlySpan<float> rows, int count) => throw new NotImplementedException();
    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();
    public void WriteDelta(StateWriter w) => throw new NotImplementedException();
    public void MergeDelta(StateReader r) => throw new NotImplementedException();
}

/// <summary>Which values share statistics. <see cref="PerChannel"/> is a seam for tensor inputs; it is refused for now.</summary>
public enum NormalizeScope : byte { PerValue, PerChannel }

/// <summary>
/// <c>clamp((x - mean) · invStd, -clip, clip)</c> in float, the exported nodes' exact arithmetic. Statistics
/// update on decision observations only, never on final observations.
/// </summary>
public sealed class ObservationNormalizer : ObservationTransform, IStateful
{
    public ObservationNormalizer(float clip = 10f) => Clip = clip;

    public float Clip { get; }
    public double Epsilon { get; init; } = 1e-8;
    public NormalizeScope Scope { get; init; } = NormalizeScope.PerValue;
    public RunningMeanStd Statistics => throw new NotImplementedException();

    public override void Setup(TransformSetup setup) => throw new NotImplementedException();
    public override void Observe(StepTable decisions, StepColumn<float> column) => throw new NotImplementedException();
    public override GraphFragment ExportObservation(ObservationSpec spec, ObservationKey input) => throw new NotImplementedException();
    public Tensor Normalize(Tensor observations) => throw new NotImplementedException();
    public void Save(StateWriter w) => throw new NotImplementedException();
    public void Load(StateReader r) => throw new NotImplementedException();
}
