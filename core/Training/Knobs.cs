using System;
using System.Collections.Generic;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>A knob's live handle: the base value at the session's clock, or an override.</summary>
public abstract class KnobControl
{
    public abstract Knob Knob { get; }
    public abstract bool Overridden { get; }
}

public sealed class KnobControl<T> : KnobControl where T : unmanaged, IComparable<T>
{
    readonly Knob<T> _knob;
    readonly Func<TrainingClock, T> _baseValue;
    T? _override;

    internal KnobControl(Knob<T> knob, Func<TrainingClock, T> baseValue)
    {
        _knob = knob;
        _baseValue = baseValue;
    }

    internal TrainingClock Clock { get; set; }
    public override Knob Knob => _knob;
    public override bool Overridden => _override.HasValue;
    /// <summary>Override, else the base value at the last clock the set saw.</summary>
    public T Value => _override ?? _baseValue(Clock);
    /// <summary>Overrides for the rest of the run (range-checked).</summary>
    public void Set(T value) =>
        _override = _knob.Allows(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), $"{_knob.Name} allows {_knob.Min}..{_knob.Max}.");
    /// <summary>Overrides for <paramref name="forSteps"/> steps, then the base value again.</summary>
    public void Override(T value, long forSteps) => throw new NotImplementedException();
}

/// <summary>
/// A trainer's knobs, declared by its algorithm through <c>AlgorithmSetup.Knob</c>. One per trainer, never
/// static. Refuses changes during an update; records each knob's metric after an update.
/// </summary>
public sealed class KnobSet
{
    public static readonly DiagnosticCode Missing = new("knob.missing");
    public static readonly DiagnosticCode SetDuringUpdate = new("knob.set_during_update");
    public static readonly DiagnosticCode NotOffered = new("training.knob_not_offered");
    public static readonly DiagnosticCode Duplicate = new("knob.duplicate");

    public KnobControl<T> Declare<T>(Knob<T> knob, Func<TrainingClock, T> baseValue) where T : unmanaged, IComparable<T> =>
        throw new NotImplementedException();
    public KnobControl<T> Get<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public KnobControl<T>? TryGet<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => throw new NotImplementedException();
    public IReadOnlyList<KnobControl> All => throw new NotImplementedException();
    /// <summary>Moves every base value to <paramref name="clock"/> (before an update).</summary>
    public void Advance(in TrainingClock clock) => throw new NotImplementedException();
    public void RecordInto(MetricFrame frame) => throw new NotImplementedException();
    internal bool Locked { get; set; }
}
