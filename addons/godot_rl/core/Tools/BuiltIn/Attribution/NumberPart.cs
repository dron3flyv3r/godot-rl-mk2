using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using GodotRL.Keys;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What the numbers an agent observes did for the action: over an episode, at the chosen step and over the whole recording.</summary>
sealed class NumberPart(ModelNumbers numbers, IReadOnlyList<ExplainedSteps> explained, Recording recording, ExplainedOutput output, RowsBy by) : IExplainedPart
{
    /// <summary>More rows cannot be told apart, so the page shows the ones that mattered most.</summary>
    const int MostRows = 40;

    /// <summary>More values in the text of a row would push the bars off the page.</summary>
    const int MostValuesInText = 4;

    readonly IReadOnlyList<NumberRow> _rows = numbers.Rows(by);

    public IReadOnlyList<RecordedStep> Sampled { get; } = recording.Sample(MeanAttribution.UsualSteps);

    public bool Knows(RecordedStep step) => explained.All(input => input.Known(step) is not null);

    public void Explain(RecordedStep step, CancellationToken cancellation)
    {
        foreach (var input in explained) input.At(step, cancellation);
    }

    public Heatmap Timeline(RecordedEpisode episode, Expression<Func<int>> option)
    {
        var steps = episode.Steps.Select(step => Knows(step) ? AttributionOf(step) : null).ToArray();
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
        float[] values = AttributionOf(step), observed = numbers.Join(input => recording.Values(step, input));
        var rows = Largest(row => MathF.Abs(row.SumOf(values)));
        return new Bars([.. rows.Select(row => row.Name)], [.. rows.Select(row => row.SumOf(values))])
        {
            Notes = [.. rows.Select(row => TextOf([.. row.Places.Select(place => observed[place])]))],
            LabelTitle = "observation",
            NoteTitle = "value",
            Sides = ForAndAgainst.Of(output),
        };
    }

    /// <summary>The part of each row in all that decided the action, the largest first; null until enough steps are explained.</summary>
    public Bars? OverTheRecording()
    {
        if (!Sampled.All(Knows)) return null;
        var sizes = explained.SelectMany(input => MeanAttribution.Of(input.Input, [.. Sampled.Select(step => input.Known(step)!)]).Values).ToArray();
        float total = sizes.Sum();
        var rows = Largest(row => row.SumOf(sizes)).OrderByDescending(row => row.SumOf(sizes)).ToArray();
        return new Bars([.. rows.Select(row => row.Name)], [.. rows.Select(row => total > 0 ? row.SumOf(sizes) / total : 0f)], MetricFormat.Percent);
    }

    /// <summary>What is not shown; empty when every row is.</summary>
    public string LeftOut => _rows.Count > MostRows ? $"The {MostRows} of {_rows.Count} that matter most." : "";

    float[] AttributionOf(RecordedStep step) => [.. explained.SelectMany(input => input.Known(step)!.Values)];

    string ChoiceAt(RecordedStep step) => explained[0].Known(step)?.Output.Choice is { } choice ? ActionWords.ChoiceOf(output.Action, choice) : "";

    /// <summary>In the order of the observations.</summary>
    IReadOnlyList<NumberRow> Largest(Func<NumberRow, float> size)
    {
        if (_rows.Count <= MostRows) return _rows;
        var kept = _rows.OrderByDescending(size).Take(MostRows).ToHashSet();
        return [.. _rows.Where(kept.Contains)];
    }

    static string TextOf(float[] values) => ActionWords.ValuesOf(values.Take(MostValuesInText)) + (values.Length > MostValuesInText ? ", …" : "");
}
