using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The page of <see cref="ObservationsTool"/>: what was found, the table of all rows, and the chosen row up close.</summary>
sealed class ObservationsPage(Recording recording, IReadOnlyList<Observed> rows, IReadOnlyList<ObservationFinding> findings)
{
    /// <summary>More rows cannot be looked through. Those with something found are always shown.</summary>
    const int MostRows = 300;

    /// <summary>Fits in a few lines of small pictures.</summary>
    const int PicturesShown = 24;

    public required Expression<Func<int>> PickRow { get; init; }
    public required Expression<Func<int>> PickEpisode { get; init; }

    /// <summary>The row to show before anyone clicked: the first with something found.</summary>
    public Observed First => findings.Count > 0 ? findings[0].Found[0] : rows[0];

    public Column Of(Observed chosen, RecordedEpisode episode) => new([
        .. findings.Count > 0 ? findings.Select(finding => finding.Sentence) : [new Text("Nothing looks wrong with what the agent saw.", TextTone.Good)],
        new Card("What the agent saw", TableOf()) { Hint = Hint },
        chosen switch
        {
            ObservedNumber number => Result.Row(SpreadOf(number), StepsOf(number, episode)),
            _ => PicturesOf(chosen),
        },
    ]);

    string Hint => string.Join(" · ", [
        NumberWords.Count(recording.Steps.Count, "step", "steps"), NumberWords.Count(recording.Episodes.Count, "episode", "episodes"),
        recording.KnowsRanges ? "values in the game's units" : "values as the network saw them: an older recording does not know the ranges",
    ]);

    Result TableOf()
    {
        var shown = Shown();
        var table = new Table<Observed>(shown, [("Observation", row => row.Name), .. rows.Any(row => row is ObservedNumber) ? NumberColumns : [], ("Found", FoundIn)]).Picks(PickRow, row => row.Place);
        return shown.Count == rows.Count ? table : Result.Column(table, new Text($"{shown.Count} of {rows.Count} values.", TextTone.Note));
    }

    IReadOnlyList<Observed> Shown()
    {
        if (rows.Count <= MostRows) return rows;
        var found = findings.SelectMany(finding => finding.Found).ToHashSet();
        var kept = rows.OrderByDescending(found.Contains).Take(Math.Max(MostRows, found.Count)).ToHashSet();
        return [.. rows.Where(kept.Contains)];
    }

    (string, Func<Observed, object>)[] NumberColumns =>
    [
        ("Spread over its range", Of(number => SpreadIn(number))),
        ("Lowest", Of(number => NumberOrEmpty(number.Lowest))),
        ("Highest", Of(number => NumberOrEmpty(number.Highest))),
        ("Range", Of(number => number.Range is { } range ? new TableCell(ObservedWords.Of(range), TextTone.Note) : Empty)),
        ("At the end", Of(number => number.HasEnds ? new TableCell(number.ShareAtEnds, IsAtItsEnds(number) ? TextTone.Warning : TextTone.Note, MetricFormat.Percent) : Empty)),
    ];

    static readonly TableCell Empty = new(null);

    static object NumberOrEmpty(float value) => float.IsNaN(value) ? Empty : value;

    /// <summary>A cell for a number; a picture has none.</summary>
    static Func<Observed, object> Of(Func<ObservedNumber, object> cell) => row => row is ObservedNumber number ? cell(number) : Empty;

    object FoundIn(Observed row)
    {
        var found = findings.Where(finding => finding.Found.Contains(row)).ToArray();
        return found.Length == 0 ? Empty
            : new TableCell(string.Join(", ", found.Select(finding => finding.Check.Label)), found[0].Level == ObservationLevel.Warning ? TextTone.Warning : TextTone.Note);
    }

    bool IsAtItsEnds(Observed row) => findings.Any(finding => finding.Check is EndOfRangeCheck && finding.Found.Contains(row));

    Histogram SpreadIn(ObservedNumber number) => !IsAtItsEnds(number) ? number.Spread
        : number.Spread with { WarnedBins = [.. number.AtLow > 0 ? [0] : Array.Empty<int>(), .. number.AtHigh > 0 ? [number.Spread.Counts.Count - 1] : Array.Empty<int>()] };

    Card SpreadOf(ObservedNumber number) => new(number.Name, SpreadIn(number)) { Hint = "how often each value came" };

    Card StepsOf(ObservedNumber number, RecordedEpisode episode) => new("Step by step", new Column([
        EpisodeButtons.Of(recording.Episodes, PickEpisode),
        new LineChart(new Series(number.Name, [.. episode.Steps.Select(step => (float)step.Number)], ValuesOf(number, episode))) { XLabel = "step" },
    ])) { Hint = $"{number.Name} in episode {episode.Number.ToString(CultureInfo.InvariantCulture)}" };

    /// <summary>Reads only the input the value is part of: the rest of the row may be a large picture.</summary>
    float[] ValuesOf(ObservedNumber number, RecordedEpisode episode)
    {
        var observations = recording.Observations;
        var input = observations.Inputs.Last(input => observations.OffsetOf(input) <= number.Place);
        int place = number.Place - observations.OffsetOf(input);
        return [.. episode.Steps.Select(step => recording.Values(step, input)[place]).Select(seen => number.Range is { } range ? range.ToGame(seen) : seen)];
    }

    Card PicturesOf(Observed row)
    {
        var input = recording.Observations.Inputs.First(input => ObservationKinds.IsPicture(input) && recording.Observations.OffsetOf(input) == row.Place);
        var shape = recording.Observations.ShapeOf(input);
        return new Card(row.Name, new PictureStrip([.. recording.Sample(PicturesShown).Select(step =>
            new PictureItem(Picture.Colors(shape[0], shape[1], recording.Values(step, input)), $"Episode {step.Episode.Number}, step {step.Number}"))]) { Layout = StripLayout.Grid })
        {
            Hint = $"{shape[1]} × {shape[0]} · some of its pictures",
        };
    }
}
