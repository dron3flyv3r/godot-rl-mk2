using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How the parts of an action read.</summary>
static class ActionWords
{
    /// <summary>The choice by the name the game gives it, or by its number.</summary>
    public static string ChoiceOf(ActionRef action, int choice) =>
        action.Branch.Labels is { } labels && choice < labels.Count ? labels[choice].Replace('_', ' ') : choice.ToString(CultureInfo.InvariantCulture);

    /// <summary>The names of all choices, or of all values.</summary>
    public static IReadOnlyList<string> PartsOf(ExplainedOutput output) =>
        [.. Enumerable.Range(0, output.Size).Select(i => output.IsChoice ? ChoiceOf(output.Action, i) : output.Size == 1 ? output.Action.Label : $"{output.Action.Label}/{i}")];

    public static string ValuesOf(IEnumerable<float> values) => string.Join(", ", values.Select(value => value.ToString("0.00", CultureInfo.InvariantCulture)));

    public static string PercentOf(float share) => share.ToString("0%", CultureInfo.InvariantCulture);
}
