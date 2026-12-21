using System;

namespace GodotRL.Curriculum;

/// <summary>The last N values of a goal, oldest first; the mean is summed in insertion order (deterministic).</summary>
internal sealed class GoalWindow(int capacity)
{
    readonly double[] _values = new double[Math.Max(1, capacity)];
    int _start;

    public int Capacity => _values.Length;
    public int Count { get; private set; }
    public bool Full => Count == _values.Length;
    public double this[int i] => _values[(_start + i) % _values.Length];

    public void Add(double value)
    {
        if (Count < _values.Length) _values[(_start + Count++) % _values.Length] = value;
        else
        {
            _values[_start] = value;
            _start = (_start + 1) % _values.Length;
        }
    }

    /// <summary>NaN when empty.</summary>
    public double Mean()
    {
        if (Count == 0) return double.NaN;
        double sum = 0;
        for (int i = 0; i < Count; i++) sum += this[i];
        return sum / Count;
    }

    public double[] ToArray()
    {
        var values = new double[Count];
        for (int i = 0; i < values.Length; i++) values[i] = this[i];
        return values;
    }
}
