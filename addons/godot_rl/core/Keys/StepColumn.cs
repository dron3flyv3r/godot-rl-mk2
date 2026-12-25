using System;

namespace GodotRL.Keys;

/// <summary>A column of a <c>StepTable</c>. Lists hold this non-generic base.</summary>
public abstract class StepColumn : Key
{
    private protected StepColumn(string name, int? width, string? label, KeyNameRules rules, bool holdsObservation) : base(name, label, rules)
    {
        if (width is < 1) throw new ArgumentOutOfRangeException(nameof(width), "A fixed width is at least 1.");
        Width = width;
        HoldsObservation = holdsObservation;
    }

    /// <summary>
    /// A column of flat observations. In a run it is as wide as the behavior's observation, and stored steps keep the
    /// images in it as bytes.
    /// </summary>
    public static StepColumn<float> OfObservation(string name, string? label = null) => StepColumn<float>.Observation(name, label);

    /// <summary>Values per row; null when the step spec sets it per behavior (<see cref="StepColumn{T}.SpecWidth"/>).</summary>
    public int? Width { get; }

    /// <summary>Made by <see cref="OfObservation"/>.</summary>
    public bool HoldsObservation { get; }

    public abstract Type Element { get; }
}

/// <summary>A typed column: element type <typeparamref name="T"/>, fixed or spec-bound width.</summary>
public sealed class StepColumn<T> : StepColumn where T : unmanaged
{
    public StepColumn(string name, int width = 1, string? label = null) : base(name, width, label, KeyNameRules.Path, holdsObservation: false) { }

    StepColumn(string name, int? width, string? label, KeyNameRules rules, bool holdsObservation = false)
        : base(name, width, label, rules, holdsObservation) { }

    /// <summary>A column whose width the step spec sets per behavior (observations, actions, masks).</summary>
    public static StepColumn<T> SpecWidth(string name, string? label = null) => new(name, null, label, KeyNameRules.Path);

    internal static StepColumn<T> Observation(string name, string? label) => new(name, null, label, KeyNameRules.Path, holdsObservation: true);

    /// <summary>A column named after another key (<c>head/&lt;name&gt;</c>, <c>setting/&lt;name&gt;</c>).</summary>
    internal static StepColumn<T> Derived(string name, int? width, string? label) => new(name, width, label, KeyNameRules.Derived);

    public override Type Element => typeof(T);
}
