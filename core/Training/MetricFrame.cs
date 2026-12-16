using System;
using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>
/// One step's metric values, each reduced by its key's <see cref="Reduce"/>. Allocation-free in the steady state.
/// </summary>
public sealed class MetricFrame
{
    struct Entry
    {
        public Metric Metric;
        public double Sum;
        public float Last, Min, Max;
        public int Count;

        public readonly float Value => Metric.Reduce switch
        {
            Reduce.Sum => (float)Sum,
            Reduce.Last => Last,
            Reduce.Min => Min,
            Reduce.Max => Max,
            _ => (float)(Sum / Count),
        };
    }

    Entry[] _entries = new Entry[16];
    readonly Dictionary<Metric, int> _slots = new();
    int _count;

    public long Step { get; set; }

    public void Record(Metric metric, float value)
    {
        ArgumentNullException.ThrowIfNull(metric);
        if (!_slots.TryGetValue(metric, out int slot))
        {
            slot = _count++;
            if (slot == _entries.Length) Array.Resize(ref _entries, _entries.Length * 2);
            _slots[metric] = slot;
            _entries[slot] = new Entry { Metric = metric, Min = value, Max = value };
        }
        ref var e = ref _entries[slot];
        e.Sum += value;
        e.Last = value;
        e.Min = Math.Min(e.Min, value);
        e.Max = Math.Max(e.Max, value);
        e.Count++;
    }

    internal void Record(Metric metric, Tensors.Tensor value) => Record(metric, value.Item());

    public float Get(Metric metric) =>
        TryGet(metric, out float value) ? value : throw new KeyNotFoundException($"'{metric}' was not recorded in this frame.");

    public bool TryGet(Metric metric, out float value)
    {
        bool found = _slots.TryGetValue(metric, out int slot);
        value = found ? _entries[slot].Value : 0;
        return found;
    }

    public int Count => _count;

    /// <summary>Entries in first-record order.</summary>
    public (Metric Metric, float Value) this[int index] =>
        (uint)index < (uint)_count ? (_entries[index].Metric, _entries[index].Value) : throw new ArgumentOutOfRangeException(nameof(index));

    public void Clear()
    {
        _slots.Clear();
        Array.Clear(_entries, 0, _count);
        _count = 0;
    }
}
