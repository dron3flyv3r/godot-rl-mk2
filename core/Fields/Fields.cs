using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Fields;

/// <summary>What a field means to a model: <c>Box(low, high, size)</c> or <c>Discrete(count)</c>.</summary>
public readonly record struct Space(bool IsDiscrete, float Low, float High, int Size)
{
    public static Space Box(float low, float high, int size) => new(false, low, high, size);
    public static Space Discrete(int count) => new(true, 0, count - 1, count);
}

/// <summary>Range of a game-facing field (actions, parameters). Not for config knobs: those use <c>[Hyper]</c>.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RangeAttribute(float low, float high) : Attribute
{
    public float Low { get; } = low;
    public float High { get; } = high;
}

/// <summary><c>[Choices(n)]</c> is <c>[Range(0, n - 1)]</c> on an <c>int</c>.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ChoicesAttribute(int count) : Attribute
{
    public int Count { get; } = count;
}

/// <summary>The field checks' diagnostic codes.</summary>
public static class FieldCodes
{
    public static readonly DiagnosticCode UnsupportedType = new("field.unsupported_type");
    public static readonly DiagnosticCode AmbiguousKind = new("value_kind.ambiguous");
    public static readonly DiagnosticCode BadRange = new("field.bad_range");
    public static readonly DiagnosticCode DuplicateName = new("field.duplicate_name");
    public static readonly DiagnosticCode OutOfRange = new("field.out_of_range");
    public static readonly DiagnosticCode BadData = new("field.bad_data");
}

/// <summary>
/// What a value kind binds: name, CLR type (null for a field declared without a CLR type, such as a
/// GDScript parameter crossing as plain data), range, choices, enum members, diagnostic path.
/// </summary>
public sealed record FieldDeclaration(string Name, Type? ClrType, RangeAttribute? Range, ChoicesAttribute? Choices,
                                      IReadOnlyList<string>? EnumMembers, string Path);

/// <summary>
/// One bound field of a schema: snake_case name, the declaring member's name, label, kind, space, flat size,
/// offset in the schema's flat row, choice labels and the declared values of a discrete field.
/// </summary>
public sealed record FieldSlot(string Name, string ClrName, string Label, ValueKind Kind, Space Space, int Size, int Offset,
                               IReadOnlyList<string>? Labels, IReadOnlyList<long>? ChoiceValues = null)
{
    /// <summary>The slot at another offset (schemas place their slots one after another).</summary>
    public FieldSlot At(int offset) => this with { Offset = offset };
}

/// <summary>
/// Descriptor of a field type (float, int, bool, enum, Godot vectors). Found by <c>Catalog&lt;ValueKind&gt;</c>;
/// author one by deriving <see cref="ValueKind{T}"/>. The non-generic members are what code without the CLR
/// type uses: the curriculum codec reading GDScript parameters, run.json, the editor.
/// </summary>
public abstract class ValueKind : Descriptor
{
    public abstract bool Accepts(Type clrType);
    public abstract FieldSlot Bind(FieldDeclaration declaration, DiagnosticList diagnostics);

    /// <summary>Plain data (number, number array, bool, declared value) to the slot's flat form.</summary>
    public abstract void FromData(object? plain, FieldSlot slot, Span<float> flat, DiagnosticList diagnostics);
    /// <summary>The slot's flat form to plain data.</summary>
    public abstract object ToData(ReadOnlySpan<float> flat, FieldSlot slot);
    /// <summary>Floats the observation form writes (a discrete field is one-hot).</summary>
    public virtual int ObservedSize(FieldSlot slot) => slot.Space.IsDiscrete ? slot.Space.Size : slot.Size;
    public virtual string Format(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}

/// <summary>The authoring base of a value kind for one unmanaged <typeparamref name="T"/>.</summary>
public abstract class ValueKind<T> : ValueKind where T : unmanaged
{
    public override bool Accepts(Type clrType) => clrType == typeof(T);

    /// <summary>The space of one field: reads Range/Choices from the declaration, reports misuse.</summary>
    protected abstract Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics);

    /// <summary>Flat form used by actions and parameters: Box = Size floats, Discrete = 1 choice index.</summary>
    public abstract void Encode(in T value, FieldSlot slot, Span<float> flat);
    public abstract T Decode(ReadOnlySpan<float> flat, FieldSlot slot);

    /// <summary>Observation form. Default: Box scaled from the range to -1..1 and clamped; Discrete one-hot.</summary>
    public virtual void Observe(in T value, FieldSlot slot, Span<float> into) => throw new NotImplementedException();

    /// <summary>Plain data: Box = number or number array, Discrete = the declared value.</summary>
    public virtual T FromData(object? plain, FieldSlot slot, DiagnosticList diagnostics) => throw new NotImplementedException();
    public virtual object ToData(in T value, FieldSlot slot) => throw new NotImplementedException();
    public virtual void Check(in T value, FieldSlot slot, DiagnosticList diagnostics) => throw new NotImplementedException();
    public virtual string Format(in T value, FieldSlot slot) => value.ToString() ?? "";

    public sealed override FieldSlot Bind(FieldDeclaration declaration, DiagnosticList diagnostics) =>
        throw new NotImplementedException();

    public sealed override void FromData(object? plain, FieldSlot slot, Span<float> flat, DiagnosticList diagnostics) =>
        Encode(FromData(plain, slot, diagnostics), slot, flat);

    public sealed override object ToData(ReadOnlySpan<float> flat, FieldSlot slot) => ToData(Decode(flat, slot), slot);
    public sealed override string Format(ReadOnlySpan<float> flat, FieldSlot slot) => Format(Decode(flat, slot), slot);
}

/// <summary>
/// The typed fields of a type (by reflection, cached) or of a list of slots (fields without a CLR type: GDScript
/// parameter sets, outside tools). Slots sit one after another in a flat row of <see cref="Size"/> floats.
/// </summary>
public class FieldSchema
{
    private protected FieldSchema(IReadOnlyList<FieldSlot> slots, DiagnosticList diagnostics)
    {
        Slots = slots;
        Diagnostics = diagnostics;
    }

    /// <summary>Reflection, once per type; cached.</summary>
    public static FieldSchema For(Type type) => throw new NotImplementedException();
    public static FieldSchema<T> For<T>() where T : struct => throw new NotImplementedException();

    /// <summary>
    /// A schema of slots bound elsewhere (the curriculum codec binds GDScript fields through
    /// <c>Catalog&lt;ValueKind&gt;.Get(id).Bind(...)</c>). Offsets are reassigned in order; duplicate names are
    /// <see cref="FieldCodes.DuplicateName"/>.
    /// </summary>
    public static FieldSchema From(IReadOnlyList<FieldSlot> slots, DiagnosticList diagnostics)
    {
        var placed = new List<FieldSlot>(slots.Count);
        int offset = 0;
        foreach (var slot in slots)
        {
            if (placed.Exists(p => p.Name == slot.Name))
                diagnostics.Error(FieldCodes.DuplicateName, slot.Name, $"'{slot.Name}' is declared twice.");
            placed.Add(slot.At(offset));
            offset += slot.Size;
        }
        return new FieldSchema(placed, diagnostics);
    }

    public IReadOnlyList<FieldSlot> Slots { get; }
    public DiagnosticList Diagnostics { get; }
    /// <summary>Floats of one flat row.</summary>
    public int Size
    {
        get
        {
            int size = 0;
            foreach (var slot in Slots) size += slot.Size;
            return size;
        }
    }

    public FieldSlot? Find(string name)
    {
        foreach (var slot in Slots)
            if (slot.Name == name) return slot;
        return null;
    }
}

/// <summary>
/// A schema over a CLR type, with allocation-free reads and writes of the flat row. A member whose CLR type differs
/// from its kind's <c>T</c> gets one accessor compiled when the schema is built: <c>double</c> ↔ <c>float</c>
/// (<see cref="FloatKind"/>), <c>long</c> ↔ <c>int</c> (<see cref="IntKind"/>, checked against the field's range at
/// bind), an enum ↔ <c>long</c> through its underlying value (<see cref="EnumKind"/>). No conversion boxes.
/// </summary>
public sealed class FieldSchema<T> : FieldSchema where T : struct
{
    FieldSchema(IReadOnlyList<FieldSlot> slots, DiagnosticList diagnostics) : base(slots, diagnostics) { }

    public void Read(in T value, Span<float> flat) => throw new NotImplementedException();
    public void Write(ref T value, ReadOnlySpan<float> flat) => throw new NotImplementedException();
}

/// <summary><c>float</c> (also accepts <c>double</c>): a Box of one value.</summary>
public sealed class FloatKind : ValueKind<float>
{
    public override string Id => "float";
    public override string Label => "Float";
    public override bool Accepts(Type clrType) => clrType == typeof(float) || clrType == typeof(double);
    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics) => throw new NotImplementedException();
    public override void Encode(in float value, FieldSlot slot, Span<float> flat) => throw new NotImplementedException();
    public override float Decode(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}

/// <summary><c>int</c> (also accepts <c>long</c>): Discrete with <c>[Choices]</c> or a range, else a Box.</summary>
public sealed class IntKind : ValueKind<int>
{
    public override string Id => "int";
    public override string Label => "Integer";
    public override bool Accepts(Type clrType) => clrType == typeof(int) || clrType == typeof(long);
    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics) => throw new NotImplementedException();
    public override void Encode(in int value, FieldSlot slot, Span<float> flat) => throw new NotImplementedException();
    public override int Decode(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}

/// <summary><c>bool</c>: Discrete(2).</summary>
public sealed class BoolKind : ValueKind<bool>
{
    public override string Id => "bool";
    public override string Label => "Toggle";
    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics) => throw new NotImplementedException();
    public override void Encode(in bool value, FieldSlot slot, Span<float> flat) => throw new NotImplementedException();
    public override bool Decode(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}

/// <summary>Any enum: Discrete over its declared members (values in <see cref="FieldSlot.ChoiceValues"/>).</summary>
public sealed class EnumKind : ValueKind<long>
{
    public override string Id => "enum";
    public override string Label => "Choice";
    public override bool Accepts(Type clrType) => clrType.IsEnum;
    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics) => throw new NotImplementedException();
    public override void Encode(in long value, FieldSlot slot, Span<float> flat) => throw new NotImplementedException();
    public override long Decode(ReadOnlySpan<float> flat, FieldSlot slot) => throw new NotImplementedException();
}
