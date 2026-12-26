using System;
using System.Globalization;
using System.Reflection;
using GodotRL.Keys;

namespace GodotRL.Config;

/// <summary>The label and the value checks of every declared setting: a config's <c>[Hyper]</c> and a tool's <c>[Option]</c> alike.</summary>
internal static class SettingRules
{
    public static string LabelOf(MemberInfo member, string? declared) => declared ?? KeyName.WordsOf(member.Name);

    public static SettingFault Missing(string label) => new($"{label} needs a value.");

    /// <summary>The number as it was written: 0.1f is 0.1, not the 0.10000000149011612 a cast gives, so a value equal to its limit fits.</summary>
    public static double NumberOf(object value) => value is float number && float.IsFinite(number)
        ? double.Parse(number.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
        : Convert.ToDouble(value, CultureInfo.InvariantCulture);

    public static SettingFault? CheckNumber(string label, double value, double min, double max)
    {
        if (!double.IsFinite(value)) return new($"{label} must be a finite number, not {Format(value)}.");
        if (value < min) return new($"{label} must be at least {Format(min)}, not {Format(value)}.", IsOutOfRange: true);
        if (value > max) return new($"{label} must be at most {Format(max)}, not {Format(value)}.", IsOutOfRange: true);
        return null;
    }

    public static SettingFault? CheckEnum(string label, Type enumType, object value) =>
        Enum.IsDefined(enumType, value) ? null : new($"{label} is {value}, which is not a {enumType.Name}.");

    static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
