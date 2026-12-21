using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Fields;

/// <summary><c>float</c> (also accepts <c>double</c>): a Box of one value, −1..1 unless <c>[Range]</c> says otherwise.</summary>
public sealed class FloatKind : ValueKind<float>
{
    public override string Id => "float";
    public override string Label => "Float";
    public override bool Accepts(Type clrType) => clrType == typeof(float) || clrType == typeof(double);

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        var (low, high) = BoxRange(declaration, diagnostics);
        return Space.Box(low, high, 1);
    }

    public override void Encode(in float value, FieldSlot slot, Span<float> flat) => flat[0] = value;
    public override float Decode(ReadOnlySpan<float> flat, FieldSlot slot) => flat[0];
}

/// <summary>
/// <c>int</c> (also accepts <c>long</c>): Discrete with <c>[Choices(n)]</c> (0 … n−1) or a whole-number <c>[Range]</c>
/// (low … high), else an unbounded Box. A discrete flat value is the choice index.
/// </summary>
public sealed class IntKind : ValueKind<int>
{
    /// <summary>More choices than this is a range, not a choice: use a float.</summary>
    public const int MaxChoices = 65536;

    public override string Id => "int";
    public override string Label => "Integer";
    public override bool Accepts(Type clrType) => clrType == typeof(int) || clrType == typeof(long);

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        if (declaration.Choices is { } choices)
        {
            if (declaration.Range is not null) diagnostics.Error(FieldCodes.BadRange, declaration.Path, "Use [Range] or [Choices], not both.");
            if (choices.Count is >= 1 and <= MaxChoices) return Space.Discrete(choices.Count);
            diagnostics.Error(FieldCodes.BadRange, declaration.Path, $"[Choices({choices.Count})] needs 1 to {MaxChoices} choices.");
            return Space.Discrete(1);
        }
        if (declaration.Range is not { } range) return Space.Box(float.NegativeInfinity, float.PositiveInfinity, 1);
        bool whole = range.Low == MathF.Floor(range.Low) && range.High == MathF.Floor(range.High);
        bool fits = range.Low >= int.MinValue && range.High <= int.MaxValue;
        if (!whole || !fits || range.Low > range.High || range.High - range.Low + 1 > MaxChoices)
        {
            diagnostics.Error(FieldCodes.BadRange, declaration.Path,
                $"[Range({Number(range.Low)}, {Number(range.High)})] on an integer needs whole ends, low ≤ high, at most {MaxChoices} values.");
            return Space.Discrete(1);
        }
        return Space.Discrete((int)(range.High - range.Low) + 1);
    }

    protected override IReadOnlyList<long> ChoiceValuesOf(FieldDeclaration declaration, Space space)
    {
        long low = declaration.Choices is null && declaration.Range is { } range ? (long)range.Low : 0;
        var values = new long[space.Size];
        for (int i = 0; i < values.Length; i++) values[i] = low + i;
        return values;
    }

    public override void Encode(in int value, FieldSlot slot, Span<float> flat)
    {
        if (!slot.Space.IsDiscrete) flat[0] = value;
        else
        {
            long index = value - slot.ChoiceValues![0];
            flat[0] = index >= 0 && index < slot.Space.Size ? index : -1;
        }
    }

    public override int Decode(ReadOnlySpan<float> flat, FieldSlot slot)
    {
        if (!slot.Space.IsDiscrete) return (int)Math.Clamp(MathF.Round(flat[0]), int.MinValue, int.MaxValue);
        int index = Math.Clamp((int)flat[0], 0, slot.Space.Size - 1);
        return (int)slot.ChoiceValues![index];
    }
}

/// <summary><c>bool</c>: Discrete(2) (false, true); observed as one value, 0 or 1.</summary>
public sealed class BoolKind : ValueKind<bool>
{
    static readonly string[] ChoiceLabels = ["false", "true"];

    public override string Id => "bool";
    public override string Label => "Toggle";

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        RefuseLimits(declaration, diagnostics);
        return Space.Discrete(2);
    }

    protected override IReadOnlyList<string> LabelsOf(FieldDeclaration declaration, IReadOnlyList<long> choiceValues) => ChoiceLabels;

    public override int ObservedSize(FieldSlot slot) => 1;
    public override void Observe(in bool value, FieldSlot slot, Span<float> into) => into[0] = value ? 1f : 0f;
    public override object ToData(in bool value, FieldSlot slot) => value;

    public override void Encode(in bool value, FieldSlot slot, Span<float> flat) => flat[0] = value ? 1f : 0f;
    public override bool Decode(ReadOnlySpan<float> flat, FieldSlot slot) => flat[0] >= 0.5f;
}

/// <summary>
/// Any enum (any underlying type): Discrete over its declared members, values in <see cref="FieldSlot.ChoiceValues"/>,
/// labels are the member names in words. The kind's value is the member's value as a <c>long</c>.
/// </summary>
public sealed class EnumKind : ValueKind<long>
{
    public override string Id => "enum";
    public override string Label => "Choice";
    public override bool Accepts(Type clrType) => clrType.IsEnum;

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        RefuseLimits(declaration, diagnostics);
        int count = MembersOf(declaration).Count;
        if (count > 0) return Space.Discrete(count);
        diagnostics.Error(FieldCodes.EnumEmpty, declaration.Path, "The enum has no members to choose from.");
        return Space.Discrete(1);
    }

    protected override IReadOnlyList<long> ChoiceValuesOf(FieldDeclaration declaration, Space space)
    {
        if (declaration.EnumValues is { } declared) return declared;
        if (declaration.ClrType is { IsEnum: true } type && DeclaredValues(type) is { Length: > 0 } values) return values;
        return base.ChoiceValuesOf(declaration, space);
    }

    protected override IReadOnlyList<string> LabelsOf(FieldDeclaration declaration, IReadOnlyList<long> choiceValues)
    {
        var members = MembersOf(declaration);
        if (members.Count != choiceValues.Count) return base.LabelsOf(declaration, choiceValues);
        var labels = new string[members.Count];
        for (int i = 0; i < labels.Length; i++) labels[i] = KeyName.WordsOf(members[i]);
        return labels;
    }

    public override void Encode(in long value, FieldSlot slot, Span<float> flat) => flat[0] = slot.IndexOfChoice(value);

    public override long Decode(ReadOnlySpan<float> flat, FieldSlot slot) =>
        slot.ChoiceValues![Math.Clamp((int)flat[0], 0, slot.Space.Size - 1)];

    /// <summary>An enum's member names in declaration order (<see cref="Enum.GetNames"/> sorts by value).</summary>
    public static string[] DeclaredNames(Type enumType) => DeclaredMembers(enumType).Select(f => f.Name).ToArray();

    /// <summary>An enum's member values in declaration order, as <c>long</c>.</summary>
    public static long[] DeclaredValues(Type enumType) =>
        DeclaredMembers(enumType).Select(f => Convert.ToInt64(f.GetRawConstantValue(), CultureInfo.InvariantCulture)).ToArray();

    static IEnumerable<FieldInfo> DeclaredMembers(Type enumType) =>
        enumType.GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.MetadataToken);

    static IReadOnlyList<string> MembersOf(FieldDeclaration declaration) =>
        declaration.EnumMembers ?? (declaration.ClrType is { IsEnum: true } type ? DeclaredNames(type) : []);
}
