using System;
using System.Globalization;
using GodotRL.Keys;

namespace GodotRL.Config;

/// <summary>
/// A setting's value in words for a run's summary: whole numbers grouped (<c>2,048</c>), small numbers in exponent form
/// (<c>1e-5</c>), others as short decimals (<c>0.0003</c>), a schedule as its value or its start and end, a switch or
/// an unset optional setting as on/off; labels in sentence case.
/// </summary>
public static class SummaryText
{
    public const string Off = "off", On = "on";
    const double ExponentBelow = 1e-4;

    public static string Of(HyperKind kind, object? value) => value switch
    {
        null => Off,
        bool b => b ? On : Off,
        _ => kind switch
        {
            HyperKind.Int or HyperKind.Long => Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString("N0", CultureInfo.InvariantCulture),
            HyperKind.Float => Number(double.Parse(((float)value).ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)),
            HyperKind.Double => Number((double)value),
            HyperKind.Schedule => ((Schedule)value).Describe(Number),
            HyperKind.Enum => KeyName.WordsOf(value.ToString()!),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
        },
    };

    /// <summary>A label in sentence case, as the editor's captions read (<c>Steps per update</c>); all-caps words stay.</summary>
    public static string Sentence(string label)
    {
        var words = label.Split(' ');
        for (int i = 1; i < words.Length; i++)
            if (words[i] != words[i].ToUpperInvariant()) words[i] = words[i].ToLowerInvariant();
        return string.Join(' ', words);
    }

    public static string Number(double value)
    {
        if (value == 0) return "0";
        double magnitude = Math.Abs(value);
        if (magnitude < ExponentBelow) return value.ToString("0.##e0", CultureInfo.InvariantCulture);
        return value.ToString("0.######", CultureInfo.InvariantCulture);
    }
}
