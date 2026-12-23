using System.Collections.Generic;
using System.Globalization;
using GodotRL.Observations;

namespace GodotRL.Models.Starting;

/// <summary>
/// A name for every value of a flat observation, the same in two specs when it is the same observation: a vector value by
/// its own name (a repeated name counts on), one without a name by its place in a vector of that size, and a tensor's by
/// its input, shape and place.
/// </summary>
internal static class ObservationLabels
{
    /// <summary>What each label begins with; a hidden feature's label (<see cref="FeatureLabels"/>) never does.</summary>
    public const string Prefix = "observation:";

    public static string[] Of(ObservationSpec spec)
    {
        var labels = new string[spec.TotalSize];
        foreach (var input in spec.Inputs)
        {
            int offset = spec.OffsetOf(input);
            if (input == ObservationKey.Vector) NameVector(spec, labels, offset);
            else
                for (int i = 0; i < spec.ShapeOf(input).Size; i++)
                    labels[offset + i] = $"{Prefix}{input.Name} {spec.ShapeOf(input)}[{Text(i)}]";
        }
        return labels;
    }

    /// <summary>The observations as a player of the game would list them: each vector value by name, a tensor once.</summary>
    public static IReadOnlyList<string> Readable(ObservationSpec spec, IEnumerable<int> values)
    {
        var names = new List<string>();
        foreach (int value in values)
        {
            string name = NameAt(spec, value);
            if (!names.Contains(name)) names.Add(name);
        }
        return names;
    }

    static void NameVector(ObservationSpec spec, string[] labels, int offset)
    {
        var seen = new Dictionary<string, int>();
        for (int i = 0; i < spec.VectorSize; i++)
        {
            if (spec.Names.Count == 0)
            {
                labels[offset + i] = $"{Prefix}value {Text(i)} of {Text(spec.VectorSize)}";
                continue;
            }
            string name = spec.Names[i];
            int before = seen.GetValueOrDefault(name);
            seen[name] = before + 1;
            labels[offset + i] = $"{Prefix}{ObservationKey.Vector.Name}/{name}#{Text(before)}";
        }
    }

    static string NameAt(ObservationSpec spec, int value)
    {
        foreach (var input in spec.Inputs)
        {
            int at = value - spec.OffsetOf(input);
            if (at < 0 || at >= spec.ShapeOf(input).Size) continue;
            if (input != ObservationKey.Vector) return input.Name;
            return spec.Names.Count > 0 ? spec.Names[at] : "value " + Text(at);
        }
        return Text(value);
    }

    static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
