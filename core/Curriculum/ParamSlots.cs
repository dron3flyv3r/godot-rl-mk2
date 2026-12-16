using System;
using System.Globalization;
using GodotRL.Diagnostics;
using GodotRL.Fields;

namespace GodotRL.Curriculum;

/// <summary>What the built-in distributions ask of a field: whole-number values, and whether flat values fit it.</summary>
public static class ParamSlots
{
    /// <summary>
    /// A discrete field (its flat value is a choice index) or a whole-number Box (an integral value type): draws
    /// land on whole numbers, ranges include both ends and ramps round.
    /// </summary>
    public static bool IsWhole(FieldSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (slot.Space.IsDiscrete) return true;
        return Type.GetTypeCode(slot.Kind.ValueType) is TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16
            or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;
    }

    /// <summary>
    /// True when <paramref name="flat"/> is one value of the field: <c>Size</c> finite components, inside the Box's
    /// range, or a whole choice index of a discrete field. Otherwise a <see cref="CurriculumCodes.BadValue"/>.
    /// </summary>
    public static bool Fits(FieldSlot slot, ReadOnlySpan<float> flat, string what, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (flat.Length != slot.Size)
        {
            diagnostics.Error(CurriculumCodes.BadValue, slot.Name, $"{slot.Label}: {what} has {flat.Length} values; the field has {slot.Size}.");
            return false;
        }
        var space = slot.Space;
        foreach (float v in flat)
        {
            bool fits = space.IsDiscrete
                ? v == MathF.Floor(v) && v >= 0 && v < space.Size
                : float.IsFinite(v) && v >= space.Low && v <= space.High && (!IsWhole(slot) || v == MathF.Floor(v));
            if (fits) continue;
            diagnostics.Error(CurriculumCodes.BadValue, slot.Name, space.IsDiscrete
                ? $"{slot.Label}: {what} is not one of its choices."
                : $"{slot.Label}: {what} {Number(v)} is outside {Number(space.Low)} … {Number(space.High)}{(IsWhole(slot) ? " or not whole" : "")}.");
            return false;
        }
        return true;
    }

    /// <summary>"1.5", "(1, 2)": flat values as text.</summary>
    public static string Text(ReadOnlySpan<float> flat)
    {
        if (flat.Length == 1) return Number(flat[0]);
        var parts = new string[flat.Length];
        for (int i = 0; i < parts.Length; i++) parts[i] = Number(flat[i]);
        return "(" + string.Join(", ", parts) + ")";
    }

    static string Number(float v) =>
        float.IsPositiveInfinity(v) ? "∞" : float.IsNegativeInfinity(v) ? "-∞" : v.ToString("0.####", CultureInfo.InvariantCulture);
}
