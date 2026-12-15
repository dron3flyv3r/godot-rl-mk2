using System;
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
