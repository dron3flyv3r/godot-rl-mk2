using System;
using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>
/// One step's metric values, each reduced by its key's <see cref="Reduce"/>. Allocation-free in the steady state.
/// </summary>
public sealed class MetricFrame
{
    readonly Dictionary<Metric, int> _slots = new();
    Entry[] _entries = new Entry[16];
    int _count;

    public long Step { get; set; }

    public void Record(Metric metric, float value)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ref var entry = ref Slot(metric);
        entry.Count++;
        entry.Last = value;
        entry.Sum += value;
        entry.Min = entry.Count == 1 ? value : Math.Min(entry.Min, value);
        entry.Max = entry.Count == 1 ? value : Math.Max(entry.Max, value);
    }

    /// <summary>The tensor's mean (its value, for a loss) as one record.</summary>
    internal void Record(Metric metric, Tensors.Tensor value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var values = value.Read();
        double sum = 0;
        foreach (float v in values) sum += v;
        Record(metric, values.Length == 1 ? values[0] : (float)(sum / Math.Max(1, values.Length)));
    }

    public float Get(Metric metric) =>
        TryGet(metric, out float value) ? value : throw new KeyNotFoundException($"No value was recorded for '{metric.Name}'.");

    public bool TryGet(Metric metric, out float value)
    {
        ArgumentNullException.ThrowIfNull(metric);
        if (_slots.TryGetValue(metric, out int index))
        {
            value = _entries[index].Reduced(metric.Reduce);
            return true;
        }
        value = 0f;
        return false;
    }

    public int Count => _count;

    /// <summary>Entries in first-record order.</summary>
    public (Metric Metric, float Value) this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            ref var entry = ref _entries[index];
            return (entry.Metric!, entry.Reduced(entry.Metric!.Reduce));
        }
    }

    public void Clear()
    {
        _slots.Clear();
        Array.Clear(_entries, 0, _count);
        _count = 0;
    }

    ref Entry Slot(Metric metric)
    {
        if (_slots.TryGetValue(metric, out int index)) return ref _entries[index];
        if (_count == _entries.Length) Array.Resize(ref _entries, _count * 2);
        _slots.Add(metric, _count);
        _entries[_count].Metric = metric;
        return ref _entries[_count++];
    }

    struct Entry
    {
        public Metric? Metric;
        public int Count;
        public double Sum;
        public float Last, Min, Max;

        public readonly float Reduced(Reduce reduce) => reduce switch
        {
            Reduce.Sum => (float)Sum,
            Reduce.Last => Last,
            Reduce.Min => Min,
            Reduce.Max => Max,
            _ => (float)(Sum / Count),
        };
    }
}
