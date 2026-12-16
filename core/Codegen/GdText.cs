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

    /// <summary>An int, or a string as a GDScript string literal.</summary>
    public static string Literal(object value) => value switch
    {
        int number => number.ToString(CultureInfo.InvariantCulture),
        string text => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"",
        _ => throw new ArgumentException($"No GDScript literal for a {value.GetType().Name}.", nameof(value)),
    };

    /// <summary><c>Lowered</c> → <c>LOWERED</c>, <c>MetricGroup</c> → <c>METRIC_GROUP</c>.</summary>
    public static string Upper(string memberName) => Keys.KeyName.SnakeOf(memberName).ToUpperInvariant();
}
