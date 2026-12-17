using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;

namespace GodotRL.Fields;

/// <summary>What a field means to a model: <c>Box(low, high, size)</c> or <c>Discrete(count)</c>.</summary>
public readonly record struct Space(bool IsDiscrete, float Low, float High, int Size)
{
    public static Space Box(float low, float high, int size) => new(false, low, high, size);
    public static Space Discrete(int count) => new(true, 0, count - 1, count);

    /// <summary>Both ends finite: observations are scaled from the range to -1..1.</summary>
    public bool IsBounded => float.IsFinite(Low) && float.IsFinite(High);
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
    public static readonly DiagnosticCode UnsupportedType = new("field.unsupported_type", Severity.Error,
        "A C# field has a type no value kind supports.",
        "Use one of the supported types the message lists.");
    public static readonly DiagnosticCode AmbiguousKind = new("value_kind.ambiguous", Severity.Error,
        "Two value kinds both accept one C# type, so a field of that type is ambiguous.",
        "Remove one of the value kinds, or make one of them accept a narrower type (in code that extends GodotRL).");
    public static readonly DiagnosticCode BadRange = new("field.bad_range", Severity.Error,
        "A field's declared range or choices are unusable (empty, not finite, or both a range and choices).",
        "Give a range with a low below its high, or a list of choices, not both.");
    public static readonly DiagnosticCode DuplicateName = new("field.duplicate_name", Severity.Error,
        "Two fields of one action set, parameter set or record have the same name; the second is left out.",
        "Rename one of the fields.");
    public static readonly DiagnosticCode OutOfRange = new("field.out_of_range", Severity.Error,
        "A value is outside its field's range, or is not one of its choices.",
        "Set a value inside the field's declared range, or one of its choices.");
    public static readonly DiagnosticCode BadData = new("field.bad_data", Severity.Error,
        "A value for a field has the wrong shape (for example text where a number is expected, or the wrong number of numbers).",
        "Give the field a value of its own type, as the field declares it.");
    public static readonly DiagnosticCode EnumEmpty = new("field.enum_empty", Severity.Error,
        "An enum field's enum has no members to choose from.",
        "Give the enum at least one member.");
    public static readonly DiagnosticCode Readonly = new("field.readonly", Severity.Error,
        "A C# field that training writes is readonly.",
        "Remove 'readonly' from the field.");
    public static readonly DiagnosticCode NoFields = new("field.no_fields", Severity.Error,
        "A C# action or parameter type has no public fields.",
        "Add public fields of a supported type to it.");
    /// <summary>Info: a struct's fields are read and written through reflection (correct, but it allocates).</summary>
    public static readonly DiagnosticCode SlowAccess = new("field.slow_access", Severity.Info,
        "A C# field set is read through reflection, which works but allocates at every decision.",
        "Nothing is wrong; for speed, use a struct of public fields so the fast path is taken.");
}

/// <summary>
/// What a value kind binds: name, CLR type (null for a field declared without a CLR type, such as a
/// GDScript parameter crossing as plain data), range, choices, enum members, diagnostic path, and the
/// enum members' values (null: the members' declared values for a CLR enum, else 0, 1, 2, …).
/// </summary>
public sealed record FieldDeclaration(string Name, Type? ClrType, RangeAttribute? Range, ChoicesAttribute? Choices,
                                      IReadOnlyList<string>? EnumMembers, string Path, IReadOnlyList<long>? EnumValues = null);

/// <summary>
/// One bound field of a schema: snake_case name, the declaring member's name, label, kind, space, flat size,
/// offset in the schema's flat row, choice labels and the declared values of a discrete field.
/// </summary>
public sealed record FieldSlot(string Name, string ClrName, string Label, ValueKind Kind, Space Space, int Size, int Offset,
                               IReadOnlyList<string>? Labels, IReadOnlyList<long>? ChoiceValues = null)
{
    /// <summary>The slot at another offset (schemas place their slots one after another).</summary>
    public FieldSlot At(int offset) => this with { Offset = offset };

    /// <summary>The choice index of a declared value; -1 when the value is not declared. Allocation-free.</summary>
    public int IndexOfChoice(long value)
    {
        var values = ChoiceValues;
        if (values is null) return -1;
        for (int i = 0; i < values.Count; i++)
            if (values[i] == value) return i;
        return -1;
    }

    /// <summary>The same layout: name, kind, space, size, offset, labels and values.</summary>
    public bool SameLayout(FieldSlot other) =>
        Name == other.Name && Kind == other.Kind && Space == other.Space && Size == other.Size && Offset == other.Offset
        && SameList(Labels, other.Labels) && SameList(ChoiceValues, other.ChoiceValues);

    static bool SameList<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a.Count != b.Count) return false;
        var eq = EqualityComparer<T>.Default;
        for (int i = 0; i < a.Count; i++)
            if (!eq.Equals(a[i], b[i])) return false;
        return true;
    }
}
