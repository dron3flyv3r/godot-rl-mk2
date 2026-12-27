using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What the numbers an agent observes did for the action: over an episode, at the chosen step and over the whole recording.</summary>
sealed class NumberPart(ModelNumbers numbers, ExplainedNumbers explained, Recording recording, ExplainedOutput output, RowsBy by) : IExplainedPart
{
    /// <summary>More rows cannot be told apart, so the page shows the ones that mattered most.</summary>
    const int MostRows = 40;

    /// <summary>More values in the text of a row would push the bars off the page.</summary>
    const int MostValuesInText = 4;

    readonly IReadOnlyList<NumberRow> _rows = numbers.Rows(by);

    public ExplainedSteps Explained => explained;

    public RecordingPart OfTheRecording { get; } = new(explained);

    public Heatmap Timeline(RecordedEpisode episode, Expression<Func<int>> option)
    {
        var steps = episode.Steps.Select(step => explained.Known(step)?.Values).ToArray();
        var rows = Largest(row => steps.OfType<float[]>().Sum(values => MathF.Abs(row.SumOf(values))));
        return new Heatmap([.. rows.Select(row => row.Name)], [], [.. rows.SelectMany(row => steps.Select(values => values is null ? float.NaN : row.SumOf(values)))])
        {
            Scale = ColorScale.Diverging,
            Sides = ForAndAgainst.Of(output),
            ColumnName = "step",
            Bands = output.IsChoice ? HeatmapBand.Runs([.. episode.Steps.Select(ChoiceAt)]) : [],
            BandsTitle = output.IsChoice ? "action" : "",
        }.PicksColumn(option, column => column + 1);
    }

    public Bars AtStep(RecordedStep step)
    {
        float[] values = explained.Known(step)!.Values, observed = numbers.Join(input => recording.Values(step, input));
        var rows = Largest(row => MathF.Abs(row.SumOf(values)));
        return new Bars([.. rows.Select(row => row.Name)], [.. rows.Select(row => row.SumOf(values))])
        {
            Notes = [.. rows.Select(row => TextOf([.. row.Places.Select(place => observed[place])]))],
            LabelTitle = "observation",
            NoteTitle = "value",
            Sides = ForAndAgainst.Of(output),
        };
    }

    /// <summary>The part of each row, and of each picture, in all that decided the action, the largest first; null until enough steps are explained.</summary>
    public Bars? OverTheRecording()
    {
        var tally = explained.OverTheRecording;
        if (!tally.IsWhole) return null;
        var (numberShares, pictureShares) = tally.Shares();
        var rows = Largest(row => row.SumOf(numberShares)).Select(row => (row.Name, Share: row.SumOf(numberShares)))
            .Concat(tally.Pictures.Zip(pictureShares, (picture, share) => (picture.Name, Share: share)))
            .OrderByDescending(row => row.Share).ToArray();
        return new Bars([.. rows.Select(row => row.Name)], [.. rows.Select(row => row.Share)], MetricFormat.Percent);
    }

    /// <summary>What the shares are of.</summary>
    public string ShareOf => explained.CountsAllPictures ? "share of the action" : "share among the numbers, without the pictures";

    /// <summary>What is not shown; empty when every row is.</summary>
    public string LeftOut => _rows.Count > MostRows ? $"The {MostRows} of {_rows.Count} that matter most." : "";

    string ChoiceAt(RecordedStep step) => explained.Known(step)?.Choice is { } choice ? ActionWords.ChoiceOf(output.Action, choice) : "";

    /// <summary>In the order of the observations.</summary>
    IReadOnlyList<NumberRow> Largest(Func<NumberRow, float> size)
    {
        if (_rows.Count <= MostRows) return _rows;
        var kept = _rows.OrderByDescending(size).Take(MostRows).ToHashSet();
        return [.. _rows.Where(kept.Contains)];
    }

    static string TextOf(float[] values) => ActionWords.ValuesOf(values.Take(MostValuesInText)) + (values.Length > MostValuesInText ? ", …" : "");
}
