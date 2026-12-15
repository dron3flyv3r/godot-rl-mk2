using System;

namespace GodotRL.Keys;

/// <summary>A column of a <c>StepTable</c>. Lists hold this non-generic base.</summary>
public abstract class StepColumn : Key
{
    private protected StepColumn(string name, int width, string? label) : base(name, label)
    {
        if (width < 0) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
    }

    /// <summary>Values per row; 0 means the width is set per behavior by the step spec.</summary>
    public int Width { get; }

    public abstract Type Element { get; }
}

/// <summary>A typed column: element type <typeparamref name="T"/>, fixed or spec-bound width.</summary>
public sealed class StepColumn<T> : StepColumn where T : unmanaged
{
    public StepColumn(string name, int width = 1, string? label = null) : base(name, width, label) { }

    public override Type Element => typeof(T);
}
