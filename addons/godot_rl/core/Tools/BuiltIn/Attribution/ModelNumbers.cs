using System;
using System.Collections.Generic;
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
        var values = Inputs.SelectMany(observations.ValueNames).Select((name, place) => (Name: name, Observation: by == RowsBy.EachValue ? name : ValueNaming.ObservationOf(name), Place: place));
        return [.. values.GroupBy(value => value.Observation, StringComparer.Ordinal)
            .Select(row => new NumberRow(row.Key, [.. row.Select(value => value.Place)]))];
    }
}
