using System;

namespace GodotRL.Keys;

/// <summary>Element kind of a <see cref="Setting"/> or <see cref="Knob"/>. Mirrored as <c>RLSetting.ScalarKind</c>.</summary>
public enum ScalarKind : byte { Float = 0, Int = 1, Bool = 2 }

/// <summary>A live, schedulable hyperparameter, recorded as <c>knob/&lt;name&gt;</c>.</summary>
public abstract class Knob : Key
{
    private protected Knob(string name, string? label) : base(name, label) =>
        Metric = Metric.Derived("knob/" + name, MetricGroup.Learning, MetricFormat.Number, Reduce.Last, Label);

    public abstract ScalarKind Kind { get; }
    public Metric Metric { get; }
    internal override Key[] DerivedKeys => [Metric];
}

public sealed class Knob<T> : Knob where T : unmanaged, IComparable<T>
{
    public Knob(string name, T min, T max, string? label = null) : base(name, label)
    {
        if (typeof(T) != typeof(float) && typeof(T) != typeof(int))
            throw new ArgumentException($"Knob '{name}': a knob holds a float or an int.", nameof(T));
        Min = min;
        Max = max;
    }

    public T Min { get; }
    public T Max { get; }
    public override ScalarKind Kind => typeof(T) == typeof(float) ? ScalarKind.Float : ScalarKind.Int;

    public bool Allows(T value) => value.CompareTo(Min) >= 0 && value.CompareTo(Max) <= 0;
}
