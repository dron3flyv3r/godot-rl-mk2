using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRL.Codegen;

/// <summary>GDScript literals and spellings.</summary>
internal static class GdText
{
    public static string Name(string id) => $"&\"{id}\"";
    public static string Names(IEnumerable<string> ids) => "[" + string.Join(", ", ids.Select(Name)) + "]";

    /// <summary>An int, a float, a bool, or a string as a GDScript string literal.</summary>
    public static string Literal(object value) => value switch
    {
        int number => number.ToString(CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        float number => Float(number, number.ToString("R", CultureInfo.InvariantCulture)),
        double number => Float(number, number.ToString("R", CultureInfo.InvariantCulture)),
        string text => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"",
        _ => throw new ArgumentException($"No GDScript literal for a {value.GetType().Name}.", nameof(value)),
    };

    /// <summary>A float in its shortest form that reads back the same (<c>1e-05</c>, <c>1.0</c>, <c>-INF</c>).</summary>
    static string Float(double value, string shortest) =>
        double.IsPositiveInfinity(value) ? "INF"
        : double.IsNegativeInfinity(value) ? "-INF"
        : double.IsNaN(value) ? "NAN"
        : shortest.Contains('E') ? shortest.ToLowerInvariant()
        : shortest.Contains('.') ? shortest : shortest + ".0";

    /// <summary><c>Lowered</c> → <c>LOWERED</c>, <c>MetricGroup</c> → <c>METRIC_GROUP</c>.</summary>
    public static string Upper(string memberName) => Keys.KeyName.SnakeOf(memberName).ToUpperInvariant();
}
