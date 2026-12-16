using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Keys;

namespace GodotRL.Fields;

/// <summary>
/// Descriptor of a field type (float, int, bool, enum, Godot vectors). Found by <c>Catalog&lt;ValueKind&gt;</c>;
/// author one by deriving <see cref="ValueKind{T}"/>. The non-generic members are what code without the CLR
/// type uses: the curriculum codec reading GDScript parameters, run.json, the editor.
/// Every span a kind reads or writes is the slot's own (<see cref="FieldSlot.Size"/> floats), not the whole row.
/// </summary>
[GdCatalog("VALUE_KINDS")]
public abstract class ValueKind : Descriptor
{
    /// <summary>The value type the kind encodes; a field of another CLR type it accepts is converted to it.</summary>
    public abstract Type ValueType { get; }
    /// <summary>
    /// Every component of a Box value is a whole number (int, a grid cell): ranges draw whole values with both ends
    /// included, ramps round, and fractional values do not fit.
    /// </summary>
    public abstract bool IsWhole { get; }
    public abstract bool Accepts(Type clrType);
    public abstract FieldSlot Bind(FieldDeclaration declaration, DiagnosticList diagnostics);

    /// <summary>Plain data (number, number array, bool, declared value) to the slot's flat form.</summary>
    public abstract void FromData(object? plain, FieldSlot slot, Span<float> flat, DiagnosticList diagnostics);
    /// <summary>The slot's flat form to plain data.</summary>
    public abstract object ToData(ReadOnlySpan<float> flat, FieldSlot slot);
    /// <summary>Floats the observation form writes (a discrete field is one-hot).</summary>
    public virtual int ObservedSize(FieldSlot slot) => slot.Space.IsDiscrete ? slot.Space.Size : slot.Size;
    public abstract string Format(ReadOnlySpan<float> flat, FieldSlot slot);
}

/// <summary>The authoring base of a value kind for one unmanaged <typeparamref name="T"/>.</summary>
public abstract class ValueKind<T> : ValueKind where T : unmanaged
{
    static readonly bool IntegralValueType = Type.GetTypeCode(typeof(T)) is TypeCode.Byte or TypeCode.SByte or TypeCode.Int16
        or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;

    public sealed override Type ValueType => typeof(T);
    /// <summary>Default: <typeparamref name="T"/> is an integral number. A kind of a struct of whole components overrides it.</summary>
    public override bool IsWhole => IntegralValueType;
    public override bool Accepts(Type clrType) => clrType == typeof(T);

    /// <summary>The space of one field: reads Range/Choices from the declaration, reports misuse.</summary>
    protected abstract Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics);

    /// <summary>The declared values of a discrete space (default 0 … count−1).</summary>
    protected virtual IReadOnlyList<long> ChoiceValuesOf(FieldDeclaration declaration, Space space)
    {
        var values = new long[space.Size];
        for (int i = 0; i < values.Length; i++) values[i] = i;
        return values;
    }

    /// <summary>The labels of a discrete space's choices (default: the values).</summary>
    protected virtual IReadOnlyList<string> LabelsOf(FieldDeclaration declaration, IReadOnlyList<long> choiceValues)
    {
        var labels = new string[choiceValues.Count];
        for (int i = 0; i < labels.Length; i++) labels[i] = choiceValues[i].ToString(CultureInfo.InvariantCulture);
        return labels;
    }

    /// <summary>Flat form used by actions and parameters: Box = Size floats, Discrete = 1 choice index (−1: undeclared).</summary>
    public abstract void Encode(in T value, FieldSlot slot, Span<float> flat);
    public abstract T Decode(ReadOnlySpan<float> flat, FieldSlot slot);

    /// <summary>Observation form. Default: Box scaled from the range to -1..1 and clamped (raw without a range); Discrete one-hot.</summary>
    public virtual void Observe(in T value, FieldSlot slot, Span<float> into)
    {
        Span<float> flat = stackalloc float[slot.Size];
        Encode(value, slot, flat);
        var space = slot.Space;
        if (space.IsDiscrete)
        {
            into[..space.Size].Clear();
            int index = (int)flat[0];
            if (index >= 0 && index < space.Size) into[index] = 1f;
            return;
        }
        for (int i = 0; i < slot.Size; i++)
            into[i] = space.IsBounded && space.High > space.Low
                ? Math.Clamp(2f * (flat[i] - space.Low) / (space.High - space.Low) - 1f, -1f, 1f)
                : flat[i];
    }

    /// <summary>Plain data: Box = number or number array, Discrete = the declared value (or its label).</summary>
    public virtual T FromData(object? plain, FieldSlot slot, DiagnosticList diagnostics)
    {
        Span<float> flat = stackalloc float[slot.Size];
        if (slot.Space.IsDiscrete) flat[0] = ChoiceIndexOf(plain, slot, diagnostics);
        else ReadNumbers(plain, slot, flat, diagnostics);
        return Decode(flat, slot);
    }

    /// <summary>Plain data: a Box of one value is a <c>double</c>, a wider Box a <c>double[]</c>, a Discrete its declared value (<c>long</c>).</summary>
    public virtual object ToData(in T value, FieldSlot slot)
    {
        Span<float> flat = stackalloc float[slot.Size];
        Encode(value, slot, flat);
        if (slot.Space.IsDiscrete)
        {
            int index = (int)flat[0];
            return index >= 0 && index < slot.Space.Size ? slot.ChoiceValues![index] : (object)(long)index;
        }
        if (slot.Size == 1) return (double)flat[0];
        var values = new double[slot.Size];
        for (int i = 0; i < values.Length; i++) values[i] = flat[i];
        return values;
    }

    /// <summary>Box: every component finite and inside the range. Discrete: a declared value.</summary>
    public virtual void Check(in T value, FieldSlot slot, DiagnosticList diagnostics)
    {
        Span<float> flat = stackalloc float[slot.Size];
        Encode(value, slot, flat);
        var space = slot.Space;
        if (space.IsDiscrete)
        {
            if (flat[0] < 0 || flat[0] >= space.Size)
                diagnostics.Error(FieldCodes.OutOfRange, slot.Name, $"{slot.Label}: {Format(value, slot)} is not one of its choices.");
            return;
        }
        for (int i = 0; i < slot.Size; i++)
            if (!float.IsFinite(flat[i]) || flat[i] < space.Low || flat[i] > space.High)
            {
                diagnostics.Error(FieldCodes.OutOfRange, slot.Name,
                    $"{slot.Label}: {Format(value, slot)} is outside {Number(space.Low)} … {Number(space.High)}.");
                return;
            }
    }

    /// <summary>Discrete: the choice's label. Box: the numbers.</summary>
    public virtual string Format(in T value, FieldSlot slot)
    {
        Span<float> flat = stackalloc float[slot.Size];
        Encode(value, slot, flat);
        if (slot.Space.IsDiscrete)
        {
            int index = (int)flat[0];
            return slot.Labels is { } labels && index >= 0 && index < labels.Count ? labels[index] : index.ToString(CultureInfo.InvariantCulture);
        }
        if (slot.Size == 1) return Number(flat[0]);
        var parts = new string[slot.Size];
        for (int i = 0; i < parts.Length; i++) parts[i] = Number(flat[i]);
        return "(" + string.Join(", ", parts) + ")";
    }

    public sealed override FieldSlot Bind(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        var space = SpaceOf(declaration, diagnostics);
        IReadOnlyList<long>? values = null;
        IReadOnlyList<string>? labels = null;
        if (space.IsDiscrete)
        {
            values = ChoiceValuesOf(declaration, space);
            labels = LabelsOf(declaration, values);
        }
        return new FieldSlot(KeyName.SnakeOf(declaration.Name), declaration.Name, KeyName.WordsOf(declaration.Name), this, space,
                             space.IsDiscrete ? 1 : space.Size, 0, labels, values);
    }

    public sealed override void FromData(object? plain, FieldSlot slot, Span<float> flat, DiagnosticList diagnostics) =>
        Encode(FromData(plain, slot, diagnostics), slot, flat);

    public sealed override object ToData(ReadOnlySpan<float> flat, FieldSlot slot) => ToData(Decode(flat, slot), slot);
    public sealed override string Format(ReadOnlySpan<float> flat, FieldSlot slot) => Format(Decode(flat, slot), slot);

    /// <summary>The range of a Box field: the declared one (finite, low &lt; high) or −1..1.</summary>
    protected static (float Low, float High) BoxRange(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        if (declaration.Choices is not null)
            diagnostics.Error(FieldCodes.BadRange, declaration.Path, "[Choices] is for int fields.");
        if (declaration.Range is not { } range) return (-1f, 1f);
        if (!float.IsFinite(range.Low) || !float.IsFinite(range.High) || range.Low >= range.High)
        {
            diagnostics.Error(FieldCodes.BadRange, declaration.Path, $"[Range({Number(range.Low)}, {Number(range.High)})] needs finite ends with low < high.");
            return (-1f, 1f);
        }
        return (range.Low, range.High);
    }

    /// <summary>A field that takes neither [Range] nor [Choices] (bool, enum).</summary>
    protected static void RefuseLimits(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        if (declaration.Range is not null || declaration.Choices is not null)
            diagnostics.Error(FieldCodes.BadRange, declaration.Path, "This field's choices are its values; it takes no [Range] or [Choices].");
    }

    protected static string Number(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    static float ChoiceIndexOf(object? plain, FieldSlot slot, DiagnosticList diagnostics)
    {
        int index = plain switch
        {
            bool b => slot.IndexOfChoice(b ? 1 : 0),
            string s => IndexOfLabel(slot, s),
            _ when Whole(plain) is { } whole => slot.IndexOfChoice(whole),
            _ => -2,
        };
        if (index == -2) diagnostics.Error(FieldCodes.BadData, slot.Name, $"{slot.Label} takes one of its choices, not {Describe(plain)}.");
        else if (index < 0) diagnostics.Error(FieldCodes.OutOfRange, slot.Name, $"{slot.Label}: {Describe(plain)} is not one of its choices.");
        return Math.Max(index, 0);
    }

    static int IndexOfLabel(FieldSlot slot, string label)
    {
        if (slot.Labels is null) return -1;
        for (int i = 0; i < slot.Labels.Count; i++)
            if (string.Equals(slot.Labels[i], label, StringComparison.OrdinalIgnoreCase) || KeyName.SnakeOf(slot.Labels[i].Replace(" ", "")) == label)
                return i;
        return -1;
    }

    static long? Whole(object? plain) => plain switch
    {
        long l => l,
        int i => i,
        double d when d == Math.Floor(d) && double.IsFinite(d) => (long)d,
        float f when f == MathF.Floor(f) && float.IsFinite(f) => (long)f,
        _ => null,
    };

    static void ReadNumbers(object? plain, FieldSlot slot, Span<float> flat, DiagnosticList diagnostics)
    {
        if (slot.Size == 1 && AsNumber(plain) is { } single)
        {
            flat[0] = single;
            return;
        }
        if (plain is IList list && list.Count == slot.Size)
        {
            for (int i = 0; i < slot.Size; i++)
            {
                if (AsNumber(list[i]) is not { } v)
                {
                    diagnostics.Error(FieldCodes.BadData, slot.Name, $"{slot.Label} takes {slot.Size} numbers, not {Describe(plain)}.");
                    return;
                }
                flat[i] = v;
            }
            return;
        }
        diagnostics.Error(FieldCodes.BadData, slot.Name,
            slot.Size == 1 ? $"{slot.Label} takes a number, not {Describe(plain)}." : $"{slot.Label} takes {slot.Size} numbers, not {Describe(plain)}.");
    }

    static float? AsNumber(object? plain) => plain switch
    {
        double d => (float)d,
        float f => f,
        long l => l,
        int i => i,
        _ => null,
    };

    static string Describe(object? plain) => plain switch
    {
        null => "nothing",
        string s => $"\"{s}\"",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => plain.GetType().Name,
    };
}
