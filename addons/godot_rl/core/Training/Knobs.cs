using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GodotRL.Config;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>A knob's live handle: the base value at the session's clock, or an override.</summary>
public abstract class KnobControl
{
    private protected KnobControl() { }

    public abstract Knob Knob { get; }
    public abstract bool Overridden { get; }
    internal abstract float Recorded { get; }
    internal abstract void Advance(in TrainingClock clock);
    /// <summary>The override and how long it lasts; the base value comes from the clock.</summary>
    internal abstract void Save(StateWriter w);
    internal abstract void Load(StateReader r);
}

public sealed class KnobControl<T> : KnobControl where T : unmanaged, IComparable<T>
{
    readonly Knob<T> _knob;
    readonly Func<TrainingClock, T> _baseValue;
    readonly KnobSet? _set;
    TrainingClock _clock;
    T _base;
    T _override;
    bool _hasOverride;
    long? _overrideUntil;

    internal KnobControl(Knob<T> knob, Func<TrainingClock, T> baseValue) : this(knob, baseValue, null) { }

    internal KnobControl(Knob<T> knob, Func<TrainingClock, T> baseValue, KnobSet? set)
    {
        _knob = knob ?? throw new ArgumentNullException(nameof(knob));
        _baseValue = baseValue ?? throw new ArgumentNullException(nameof(baseValue));
        _set = set;
        _base = Clamped(baseValue(_clock));
    }

    public override Knob Knob => _knob;
    public override bool Overridden => _hasOverride && (_overrideUntil is not { } until || _clock.Steps < until);

    /// <summary>Override, else the base value at the last clock the set saw, kept inside the knob's range.</summary>
    public T Value => Overridden ? _override : _base;

    /// <summary>Overrides for the rest of the run (range-checked).</summary>
    public void Set(T value) => Apply(value, null);

    /// <summary>Overrides for <paramref name="forSteps"/> steps, then the base value again.</summary>
    public void Override(T value, long forSteps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(forSteps);
        Apply(value, _clock.Steps + forSteps);
    }

    internal override float Recorded
    {
        get
        {
            T value = Value;
            return typeof(T) == typeof(float) ? Unsafe.As<T, float>(ref value) : Unsafe.As<T, int>(ref value);
        }
    }

    internal override void Advance(in TrainingClock clock)
    {
        _clock = clock;
        _base = Clamped(_baseValue(clock));
    }

    internal override void Save(StateWriter w)
    {
        w.Long("overridden", _hasOverride ? 1 : 0);
        w.Bytes("value", MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in _override)));
        w.Long("until", _overrideUntil ?? -1);
    }

    internal override void Load(StateReader r)
    {
        bool overridden = r.Long("overridden") != 0;
        var value = r.Bytes("value");
        long until = r.Long("until");
        if (value.Length != Unsafe.SizeOf<T>())
        {
            r.Diagnostics.Error(StateReader.SizeMismatch, _knob.Name, $"{value.Length} bytes are saved for the value, {Unsafe.SizeOf<T>()} are expected.");
            return;
        }
        _hasOverride = overridden;
        _override = MemoryMarshal.Read<T>(value);
        _overrideUntil = until >= 0 ? until : null;
    }

    void Apply(T value, long? until)
    {
        if (_set is { Locked: true })
            throw DiagnosticException.Of(KnobSet.SetDuringUpdate, _knob.Name, $"'{_knob.Name}' cannot change during an update; change it between updates.");
        if (!_knob.Allows(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, $"'{_knob.Name}' takes values in [{_knob.Min}, {_knob.Max}].");
        _override = value;
        _hasOverride = true;
        _overrideUntil = until;
    }

    T Clamped(T value) => value.CompareTo(_knob.Min) < 0 ? _knob.Min : value.CompareTo(_knob.Max) > 0 ? _knob.Max : value;
}

/// <summary>
/// A trainer's knobs, declared by its algorithm through <c>AlgorithmSetup.Knob</c>. One per trainer, never
/// static. Refuses changes during an update; records each knob's metric after an update. Its state is each knob's
/// override (value and end), under the knob's name; base values follow the clock, so a loader calls
/// <see cref="Advance"/> after loading.
/// </summary>
public sealed class KnobSet : IStateful
{
    public static readonly DiagnosticCode Missing = new("knob.missing", Severity.Error,
        "A training knob was asked for where none is declared.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
    public static readonly DiagnosticCode SetDuringUpdate = new("knob.set_during_update", Severity.Error,
        "A training knob was changed during an update.",
        "Change knobs between updates, for example in a module's update callback (in code that extends GodotRL).");
    public static readonly DiagnosticCode NotOffered = new("training.knob_not_offered", Severity.Error,
        "A module asked to steer a training setting the algorithm does not have.",
        "Use the module with an algorithm that offers that setting, or remove the module.");
    public static readonly DiagnosticCode Duplicate = new("knob.duplicate", Severity.Error,
        "A training knob is declared twice.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    readonly List<KnobControl> _controls = new();

    public KnobControl<T> Declare<T>(Knob<T> knob, Func<TrainingClock, T> baseValue) where T : unmanaged, IComparable<T>
    {
        ArgumentNullException.ThrowIfNull(knob);
        if (Find(knob) is not null)
            throw DiagnosticException.Of(Duplicate, knob.Name, $"The knob '{knob.Name}' is declared twice.");
        var control = new KnobControl<T>(knob, baseValue, this);
        _controls.Add(control);
        return control;
    }

    public KnobControl<T> Get<T>(Knob<T> knob) where T : unmanaged, IComparable<T> =>
        TryGet(knob) ?? throw DiagnosticException.Of(Missing, knob.Name, $"No knob '{knob.Name}' is declared here.");

    public KnobControl<T>? TryGet<T>(Knob<T> knob) where T : unmanaged, IComparable<T> => Find(knob) as KnobControl<T>;

    public IReadOnlyList<KnobControl> All => _controls;

    /// <summary>Moves every base value to <paramref name="clock"/> (before an update).</summary>
    public void Advance(in TrainingClock clock)
    {
        foreach (var control in _controls) control.Advance(clock);
    }

    public void RecordInto(MetricFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        foreach (var control in _controls) frame.Record(control.Knob.Metric, control.Recorded);
    }

    internal bool Locked { get; set; }

    public void Save(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        foreach (var control in _controls) control.Save(w.Child(control.Knob.Name));
    }

    /// <summary>A knob not in the saved state keeps no override (a knob added since the save).</summary>
    public void Load(StateReader r)
    {
        ArgumentNullException.ThrowIfNull(r);
        foreach (var control in _controls)
            if (r.HasChild(control.Knob.Name)) control.Load(r.Child(control.Knob.Name));
    }

    KnobControl? Find(Knob knob)
    {
        foreach (var control in _controls)
            if (ReferenceEquals(control.Knob, knob) || control.Knob.Equals(knob)) return control;
        return null;
    }
}
