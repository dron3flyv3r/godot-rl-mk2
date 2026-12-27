using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Some values that make one row of the page, by their places in <see cref="ModelNumbers.Join"/>.</summary>
sealed record NumberRow(string Name, IReadOnlyList<int> Places)
{
    public float SumOf(IReadOnlyList<float> values) => Places.Sum(place => values[place]);
}

/// <summary>The inputs of a model that are numbers and no pictures, one after the other as a single row of values.</summary>
sealed class ModelNumbers(ObservationSpec observations)
{
    public IReadOnlyList<ObservationKey> Inputs { get; } = [.. observations.Inputs.Where(input => !ObservationKinds.IsPicture(input))];

    public float[] Join(Func<ObservationKey, IReadOnlyList<float>> valuesOf) => [.. Inputs.SelectMany(valuesOf)];

    public IReadOnlyList<NumberRow> Rows(RowsBy by)
    {
        var values = Inputs.SelectMany(NamesOf).Select((name, place) => (Name: name, Observation: by == RowsBy.EachValue ? name : ObservationOf(name), Place: place));
        return [.. values.GroupBy(value => value.Observation, StringComparer.Ordinal)
            .Select(row => new NumberRow(row.Key, [.. row.Select(value => value.Place)]))];
    }

    IEnumerable<string> NamesOf(ObservationKey input)
    {
        if (input == ObservationKey.Vector) return observations.Names.Count > 0 ? observations.Names : Enumerable.Range(0, observations.VectorSize).Select(i => $"value {i}");
        int size = observations.ShapeOf(input).Size;
        return size == 1 ? [input.Name] : Enumerable.Range(0, size).Select(i => $"{input.Name}/{i}");
    }

    /// <summary>The values of one observation are named <c>velocity/0</c>, <c>velocity/1</c>.</summary>
    static string ObservationOf(string name)
    {
        int slash = name.LastIndexOf('/');
        return slash > 0 && int.TryParse(name.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _) ? name[..slash] : name;
    }
}
