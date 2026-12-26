using System;
using System.Collections.Generic;
using GodotRL.Algorithms;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.Models.Starting;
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
public sealed record GraphFragment(IReadOnlyList<GraphNode> Nodes, string Output, IReadOnlyList<FragmentWeight>? Weights = null)
{
    /// <summary>No nodes: the network reads <paramref name="input"/> as the agent wrote it.</summary>
    public static GraphFragment Unchanged(ObservationKey input) => new([], input.Name);
}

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
    /// <summary>The type has an <see cref="OnSteps"/> of its own; the closed steps are copied out only for those.</summary>
    internal bool ReadsClosedSteps => GetType().GetMethod(nameof(OnSteps), [typeof(StepTable)])!.DeclaringType != typeof(StepTransform);
    /// <summary>
    /// Learner only, once per update, with the steps added since the last one: train own parts. They are a
    /// <see cref="StepTable.Stored"/> table: read observations with <c>steps.Tensor(column)</c> or <c>steps.ReadRow</c>.
    /// </summary>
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
    /// <summary>
    /// True when images always come out of <see cref="Observe"/> as they went in. False (the default) has them checked once more
    /// after it, since stored steps hold images from 0 to 1 only.
    /// </summary>
    public virtual bool KeepsImages => false;
    /// <summary>The nodes that do the same in the exported graph; <see cref="GraphFragment.Unchanged"/> for an input it leaves alone.</summary>
    public abstract GraphFragment ExportObservation(ObservationSpec spec, ObservationKey input);

    /// <summary>
    /// Takes over what the transform of a model's run did (<see cref="ExportObservation"/>'s nodes in the file), after
    /// <see cref="StepTransform.Setup"/>. False (the default) when the model holds nothing of this kind, or other settings: the
    /// run cannot start from it then.
    /// </summary>
    public virtual bool StartFrom(StartScaling model) => false;
}
