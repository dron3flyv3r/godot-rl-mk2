using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Reads all steps of a recording into one <see cref="Observed"/> for each value and each picture, in the order of the observations.</summary>
static class ObservedRows
{
    /// <summary>The recording is read step by step, never whole: with pictures it can be larger than the memory.</summary>
    public static IReadOnlyList<Observed> Of(Recording recording, ToolRun run)
    {
        var inputs = recording.Observations.Inputs;
        var rows = new List<Observed>();
        for (int i = 0; i < inputs.Count; i++)
        {
            run.Report((double)i / inputs.Count, $"Reading {recording.Steps.Count:N0} steps");
            rows.AddRange(ObservationKinds.IsPicture(inputs[i]) ? [PictureOf(recording, inputs[i], run.Cancellation)] : NumbersOf(recording, inputs[i], run.Cancellation));
        }
        return rows;
    }

    static ObservedPicture PictureOf(Recording recording, ObservationKey input, CancellationToken cancellation)
    {
        var first = recording.Values(recording.Steps[0], input);
        return new ObservedPicture(recording.Observations.OffsetOf(input), input.Name)
        {
            Steps = recording.Steps.Count,
            IsScaledByModel = recording.Source?.ScalesInputs,
            Shape = recording.Observations.ShapeOf(input),
            NeverChanged = recording.Steps.All(step =>
            {
                cancellation.ThrowIfCancellationRequested();
                return recording.Values(step, input).AsSpan().SequenceEqual(first);
            }),
        };
    }

    static IEnumerable<ObservedNumber> NumbersOf(Recording recording, ObservationKey input, CancellationToken cancellation)
    {
        int start = recording.Observations.OffsetOf(input);
        NumberTally[] tallies = [.. recording.Observations.ValueNames(input).Select((name, i) => new NumberTally(start + i, name, recording.RangeOf(start + i), recording.KnowsRanges))];
        ForEachValue((tally, value) => tally.Reach(value));
        ForEachValue((tally, value) => tally.Spread(value));
        return tallies.Select(tally => tally.ToObserved(recording.Source?.ScalesInputs));

        void ForEachValue(Action<NumberTally, float> add)
        {
            foreach (var step in recording.Steps)
            {
                cancellation.ThrowIfCancellationRequested();
                var values = recording.Values(step, input);
                for (int i = 0; i < tallies.Length; i++) add(tallies[i], values[i]);
            }
        }
    }
}
