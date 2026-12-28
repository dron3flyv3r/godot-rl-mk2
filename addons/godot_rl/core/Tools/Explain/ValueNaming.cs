using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>What the single values of an observation are called.</summary>
static class ValueNaming
{
    /// <summary>One for each value of the input: the names the game gave, or the input's name and a place ("rays/3").</summary>
    public static IEnumerable<string> ValueNames(this ObservationSpec observations, ObservationKey input)
    {
        if (input == ObservationKey.Vector) return observations.Names.Count > 0 ? observations.Names : Enumerable.Range(0, observations.VectorSize).Select(i => $"value {i}");
        int size = observations.ShapeOf(input).Size;
        return size == 1 ? [input.Name] : Enumerable.Range(0, size).Select(i => $"{input.Name}/{i}");
    }

    /// <summary>The observation a value belongs to: "velocity" for <c>velocity/0</c> and <c>velocity/1</c>.</summary>
    public static string ObservationOf(string name)
    {
        int slash = name.LastIndexOf('/');
        return slash > 0 && int.TryParse(name.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _) ? name[..slash] : name;
    }
}
