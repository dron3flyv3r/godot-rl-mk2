using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The page of <see cref="InputAttributionTool"/> for one step: that step at once, then the episode and the recording as they get ready.</summary>
sealed class AttributionPage
{
    public required ExplainedOutput Output { get; init; }
    public required Recording Recording { get; init; }
    public required IReadOnlyList<RecordedEpisode> Episodes { get; init; }
    public required RecordedStep Step { get; init; }
    public required Tensor? Memory { get; init; }
    public required IReadOnlyList<PicturePart> Pictures { get; init; }

    /// <summary>Null for an agent that sees pictures only.</summary>
    public required NumberPart? Numbers { get; init; }

    public required Expression<Func<int>> PickEpisode { get; init; }
    public required Expression<Func<int>> PickStep { get; init; }

    public required StepStore Store { get; init; }

    IReadOnlyList<IExplainedPart> Parts => Numbers is null ? Pictures : [.. Pictures, Numbers];

    public void Fill(ToolRun run)
    {
        var window = ExplainedWindow.Around(Step, Store.MostSteps(Parts.Sum(part => (long)part.Explained.ValuesPerStep)));
        Store.Show(Parts.Select(part => part.Explained), window.Steps);
        foreach (var part in Parts) part.Explain(Step, run.Cancellation);
        var parameters = Output.Model.Pass(Recording.Rows([Step]), Memory).Parameters;
        var work = new ExplainingWork(run, () => Whole(parameters, window));
        work.Do($"Explaining episode {Step.Episode.Number}", window.Steps, Parts);
        if (Numbers is not null) work.Do("Explaining the whole recording", Recording.Sample(MeanAttribution.UsualSteps), [Numbers.OfTheRecording]);
        run.Show(Whole(parameters, window));
    }

    Column Whole(Tensor parameters, ExplainedWindow window) => new([
        .. RecordingNotes.Of(Output.Model, Recording),
        .. window.Note.Length > 0 ? (Result[])[new Text(window.Note)] : [],
        Pictures.Count > 0 ? EpisodeCard.Of(Recording, Episodes, Step, PickEpisode, [.. Pictures.Select(BesideTheAction(parameters))])
            : EpisodeCard.Of(Recording, Episodes, Step, PickEpisode, TimelineResults()),
        .. Pictures.Select(StripOf),
        .. Numbers is null ? [] : NumberCards(parameters),
    ]);

    /// <summary>The first picture shares its line with what the agent did.</summary>
    Func<PicturePart, int, Result> BesideTheAction(Tensor parameters) => (part, place) =>
        new Row(place == 0 ? [.. part.Beside(Step), DidOf(parameters)] : [.. part.Beside(Step)]) { Shares = [2, 2, 1] };

    Column DidOf(Tensor parameters)
    {
        var did = new StepAction(Output, Recording, Step, parameters, Memory);
        return Result.Column([new Text(did.Title), did.Result, .. did.IsForced ? (Result[])[new Text(StepAction.OnlyChoice)] : []]);
    }

    Card StripOf(PicturePart part) =>
        new("Steps", new Column([
            new PictureStrip([.. part.Strip(Step.Episode)]) { HasBars = true }.Picks(PickStep, item => item + 1),
            new Text(Output.IsChoice ? "The number and bar: how much the brightest spot changes the score of the choice."
                : $"The number and bar: how much the brightest spot changes {Output.Action.Label}, in its own unit."),
        ])) { Hint = "click one to look at it" };

    IEnumerable<Result> TimelineResults() => Numbers!.LeftOut is { Length: > 0 } note ? [Numbers.Timeline(Step.Episode, PickStep), new Text(note)] : [Numbers.Timeline(Step.Episode, PickStep)];

    IEnumerable<Result> NumberCards(Tensor parameters)
    {
        if (Pictures.Count > 0) yield return new Card("Numbers, step by step", new Column([.. TimelineResults()]));
        var did = new StepAction(Output, Recording, Step, parameters, Memory);
        yield return new Row([
            new Card($"Step {Step.Number}: {did.Words}", Numbers!.AtStep(Step)) { Hint = did.Certainty },
            new Card("Whole recording", Numbers.OverTheRecording() ?? (Result)new Text("Working it out…")) { Hint = Numbers.ShareOf },
        ]) { Shares = [4, 3] };
    }
}
