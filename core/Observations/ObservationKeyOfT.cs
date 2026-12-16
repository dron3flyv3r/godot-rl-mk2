using System;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.Keys;

namespace GodotRL.Observations;

/// <summary>
/// One packed observation value, declared once as a <c>static readonly</c> field: its name, its <see cref="ValueKind{T}"/>
/// (found from <typeparamref name="T"/>) and its range, which scales the value to -1..1 (an <c>int</c> key with a whole range
/// is discrete: <c>new ObservationKey&lt;int&gt;("gear", 0, 3)</c> observes one-hot over four values).
/// Written under the writing sensor's prefix, so two sensors may each declare a key of the same name.
/// <c>T</c> is a type whose own kind takes it as is: <c>float</c>, <c>int</c>, <c>bool</c>, a Godot vector or an outside
/// kind's value type.
/// </summary>
/// <typeparam name="T">The value type the key observes.</typeparam>
public sealed class ObservationKey<T> where T : unmanaged
{
    public static readonly DiagnosticCode UnsupportedType = new("observation.key_type");
    public static readonly DiagnosticCode BadName = new("observation.key_name");

    readonly ValueKind<T> _kind;

    /// <summary>A key with the declared <paramref name="low"/>..<paramref name="high"/> (both, or neither for the kind's default).</summary>
    public ObservationKey(string name, float? low = null, float? high = null)
    {
        try { KeyName.Check(name, KeyNameRules.Path); }
        catch (ArgumentException e) { throw DiagnosticException.Of(BadName, name, e.Message); }
        if (low.HasValue != high.HasValue)
            throw DiagnosticException.Of(UnsupportedType, name, "Give both ends of the range or neither.");
        Name = name;
        var problems = new DiagnosticList();
        var kind = FieldSchema.KindFor(typeof(T), name, problems);
        if (kind is not ValueKind<T> typed)
            throw problems.HasErrors ? new DiagnosticException(problems)
                : DiagnosticException.Of(UnsupportedType, name, $"The kind '{kind?.Id}' does not take {typeof(T).Name} as is.");
        _kind = typed;
        var range = low.HasValue ? new RangeAttribute(low.Value, high!.Value) : null;
        Slot = _kind.Bind(new FieldDeclaration(name, typeof(T), range, null, null, name), problems);
        if (problems.HasErrors) throw new DiagnosticException(problems);
    }

    public string Name { get; }
    public FieldSlot Slot { get; }
    /// <summary>The floats one value writes: the slot's size, or the count of a discrete key's choices.</summary>
    public int ObservedSize => _kind.ObservedSize(Slot);

    /// <summary>Writes the scaled value into <paramref name="into"/>, which holds <see cref="ObservedSize"/> floats. Allocation-free.</summary>
    public void Observe(in T value, Span<float> into) => _kind.Observe(value, Slot, into);

    public override string ToString() => Name;
}
