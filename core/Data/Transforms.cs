using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.NN.Graphs;
using GodotRL.Observations;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.Data;

/// <summary>Nodes a transform adds in front of the exported graph (for the normalizer: constant, binary, map clamp).</summary>
public sealed record GraphFragment(IReadOnlyList<GraphNode> Nodes, string Output);

/// <summary>What a transform is set up with: observations, columns, the state tree.</summary>
public sealed record TransformSetup(ObservationSpec Observations, StepSpec Steps, StateTree State, DiagnosticList Diagnostics);

/// <summary>Changes step rows before they reach the store (and the decision rows before the policy).</summary>
public abstract class StepTransform
{
    public virtual void Setup(TransformSetup setup) { }
    public abstract void Apply(StepTable rows);
}

/// <summary>A transform of observations; exported to the model as a graph fragment in front of the input.</summary>
public abstract class ObservationTransform : StepTransform
{
    /// <summary>The fragment that does at inference what <see cref="StepTransform.Apply"/> does; null when not exportable.</summary>
    public abstract GraphFragment? ExportObservation(ObservationSpec spec, ObservationKey input);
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

/// <summary>When the normalizer's statistics update.</summary>
public enum NormalizeScope : byte { Training, Frozen }

/// <summary><c>clamp((x - mean) / sqrt(var + eps), -clip, clip)</c>; statistics update on collected rows only.</summary>
public sealed class ObservationNormalizer : ObservationTransform
{
    public const float Epsilon = 1e-8f;

    public ObservationNormalizer(float clip = 10f) => Clip = clip;

    public float Clip { get; }
    public NormalizeScope Scope { get; set; }
    public RunningMeanStd Statistics => throw new NotImplementedException();

    public override void Setup(TransformSetup setup) => throw new NotImplementedException();
    public override void Apply(StepTable rows) => throw new NotImplementedException();
    public override GraphFragment? ExportObservation(ObservationSpec spec, ObservationKey input) => throw new NotImplementedException();
    public Tensor Normalize(Tensor observations) => throw new NotImplementedException();
}
