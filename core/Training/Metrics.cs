using System;
using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>
/// One step's metric values, each reduced by its key's <see cref="Reduce"/>. Allocation-free in the steady state.
/// </summary>
public sealed class MetricFrame
{
    public long Step { get; set; }
    public void Record(Metric metric, float value) => throw new NotImplementedException();
    internal void Record(Metric metric, Tensors.Tensor value) => throw new NotImplementedException();
    public float Get(Metric metric) => throw new NotImplementedException();
    public bool TryGet(Metric metric, out float value) => throw new NotImplementedException();
    public int Count => throw new NotImplementedException();
    /// <summary>Entries in first-record order.</summary>
    public (Metric Metric, float Value) this[int index] => throw new NotImplementedException();
    public void Clear() => throw new NotImplementedException();
}

/// <summary>Game metrics recorded between updates, tagged with the table version they came from.</summary>
public sealed class GameMetrics
{
    public void Record(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    public void ReduceInto(MetricFrame frame) => throw new NotImplementedException();
    public void Clear() => throw new NotImplementedException();
}

/// <summary>A knob's live handle: the base value, or an override.</summary>
public abstract class KnobControl
{
    public abstract Knob Knob { get; }
    public abstract bool Overridden { get; }
}

public sealed class KnobControl<T> : KnobControl where T : unmanaged, IComparable<T>
{
    internal KnobControl(Knob<T> knob, Func<T> baseValue) => throw new NotImplementedException();
    public override Knob Knob => throw new NotImplementedException();
    public override bool Overridden => throw new NotImplementedException();
    /// <summary>Override, else the base value.</summary>
    public T Value => throw new NotImplementedException();
    /// <summary>Overrides for the rest of the run.</summary>
    public void Set(T value) => throw new NotImplementedException();
    /// <summary>Overrides, then the base value again.</summary>
    public void Override(T value, long forSteps) => throw new NotImplementedException();
}

/// <summary>A trainer's knobs. One per trainer, never static.</summary>
public sealed class KnobSet
{
    public static readonly DiagnosticCode Missing = new("knob.missing");
    public static readonly DiagnosticCode SetDuringUpdate = new("knob.set_during_update");
    public static readonly DiagnosticCode NotOffered = new("training.knob_not_offered");

    public KnobControl<T> Declare<T>(Knob<T> knob, Func<T> baseValue) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public KnobControl<T> Get<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public KnobControl<T>? TryGet<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public IReadOnlyList<KnobControl> All => throw new NotImplementedException();
    internal bool Locked { get; set; }
}
