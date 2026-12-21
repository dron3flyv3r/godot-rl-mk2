using System;

namespace GodotRL.Keys;

/// <summary>A per-agent policy setting read in the forward pass (temperature is an ordinary one).</summary>
public abstract class Setting : Key
{
    private protected Setting(string name, ScalarKind kind, float defaultValue, float min, float max, string? label)
        : base(name, label)
    {
        Kind = kind;
        DefaultValue = defaultValue;
        Min = min;
        Max = max;
        Column = StepColumn<float>.Derived("setting/" + name, 1, Label);
    }

    public ScalarKind Kind { get; }
    public float DefaultValue { get; }
    public float Min { get; }
    public float Max { get; }

    /// <summary>Where the value used for a step is stored when the trainer keeps it.</summary>
    public StepColumn<float> Column { get; }
    internal override Key[] DerivedKeys => [Column];

    public bool Allows(float value) => !float.IsNaN(value) && value >= Min && value <= Max;
}

public sealed class Setting<T> : Setting where T : unmanaged
{
    public Setting(string name, T defaultValue, T? min = null, T? max = null, string? label = null)
        : base(name, KindOf(), ToFloat(defaultValue), min is { } lo ? ToFloat(lo) : float.NegativeInfinity,
               max is { } hi ? ToFloat(hi) : float.PositiveInfinity, label) =>
        DefaultValue = defaultValue;

    public new T DefaultValue { get; }

    static ScalarKind KindOf() =>
        typeof(T) == typeof(float) ? ScalarKind.Float
        : typeof(T) == typeof(int) ? ScalarKind.Int
        : typeof(T) == typeof(bool) ? ScalarKind.Bool
        : throw new ArgumentException("A setting holds a float, an int or a bool.", nameof(T));

    static float ToFloat(T value) => value switch
    {
        float f => f,
        int i => i,
        bool b => b ? 1f : 0f,
        _ => throw new ArgumentException("A setting holds a float, an int or a bool.", nameof(value)),
    };
}
