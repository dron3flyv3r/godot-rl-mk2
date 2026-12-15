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

/// <summary>What a value kind binds: name, CLR type, range, choices, enum members, diagnostic path.</summary>
public sealed record FieldDeclaration(string Name, Type ClrType, RangeAttribute? Range, ChoicesAttribute? Choices,
                                      IReadOnlyList<string>? EnumMembers, string Path);

/// <summary>One bound field of a schema.</summary>
public sealed record FieldSlot(string Name, string ClrName, string Label, ValueKind Kind, Space Space, int Size, int Offset,
                               IReadOnlyList<string>? Labels);

/// <summary>
/// Descriptor of a field type (float, int, bool, enum, Godot vectors). Seam for C# action structs, parameter
/// sets and declarative observations; the GDScript twin is <c>value_kinds.gd</c>.
/// </summary>
public abstract class ValueKind : Descriptor
{
    public abstract bool Accepts(Type clrType);
    public abstract FieldSlot Bind(FieldDeclaration declaration, DiagnosticList diagnostics);
}

/// <summary>The typed fields of a type, built once by reflection and cached.</summary>
public sealed class FieldSchema
{
    FieldSchema() { }
    public static FieldSchema For(Type type) => throw new NotImplementedException();
    public static FieldSchema For<T>() => For(typeof(T));
    public IReadOnlyList<FieldSlot> Slots => throw new NotImplementedException();
    public DiagnosticList Diagnostics => throw new NotImplementedException();
}
