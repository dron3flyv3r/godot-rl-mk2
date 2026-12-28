using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How numbers and lists read inside a sentence.</summary>
static class NumberWords
{
    public const int UsualDigits = 3;
    const int MostDigits = 9;

    /// <summary>With this many digits, without zeros at the end; whole numbers are never rounded: 2.18, 85.4, 1,000.</summary>
    public static string Of(double value, int digits = UsualDigits)
    {
        if (!double.IsFinite(value)) return value.ToString(CultureInfo.InvariantCulture);
        int whole = value == 0 ? 1 : (int)Math.Floor(Math.Log10(Math.Abs(value))) + 1;
        int decimals = Math.Clamp(digits - whole, 0, 15);
        double rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        return (rounded == 0 ? 0 : rounded).ToString("#,0." + new string('#', decimals), CultureInfo.InvariantCulture);
    }

    /// <summary>Two values with as many digits as it takes to tell them apart.</summary>
    public static (string First, string Second) Apart(Func<double, int, string> text, double first, double second, int digits = UsualDigits)
    {
        while (digits < MostDigits && first != second && text(first, digits) == text(second, digits)) digits++;
        return (text(first, digits), text(second, digits));
    }

    /// <summary>"5 to 24", told apart as <see cref="Apart"/> does; only the one when both are the same.</summary>
    public static string FromTo(Func<double, int, string> text, double from, double to)
    {
        var (first, second) = Apart(text, from, to);
        return first == second ? first : $"{first} to {second}";
    }

    /// <summary>"under 1%" for a share that is there but would read as none, "over 99%" for one that is not all but would read as all.</summary>
    public static string PercentOf(double share) => share switch
    {
        > 0 and < 0.005 => "under 1%",
        >= 0.995 and < 1 => "over 99%",
        _ => ActionWords.PercentOf((float)share),
    };

    /// <summary>"a, b and c".</summary>
    public static string List(IReadOnlyList<string> parts) =>
        parts.Count <= 1 ? string.Concat(parts) : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

    public static string Count(int count, string one, string several) => $"{count.ToString("N0", CultureInfo.InvariantCulture)} {(count == 1 ? one : several)}";
}
