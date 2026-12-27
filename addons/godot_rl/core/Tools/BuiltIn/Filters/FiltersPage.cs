using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The page of <see cref="FiltersTool"/> for one step: the answers at once, then what is true of the filters over the recording.</summary>
sealed class FiltersPage
{
    readonly NetworkPass _pass;
    readonly FilterAnswers _answers;

    public FiltersPage(ModelNetwork model, Recording recording, LayerRef layer, ActionRef action, RecordedStep step, Tensor? memory)
    {
        (Output, Recording, Layer, Step, Memory) = (ExplainedOutput.Of(model, action), recording, layer, step, memory);
        _pass = model.Pass(recording.Rows([step]), memory);
        _answers = FilterAnswers.Of(_pass, layer);
    }

    ExplainedOutput Output { get; }
    Recording Recording { get; }
    LayerRef Layer { get; }
    RecordedStep Step { get; }
    Tensor? Memory { get; }

    public required StepPictures Pictures { get; init; }
    public required FilterFacts Facts { get; init; }
    public required FilterOrder Order { get; init; }

    /// <summary>The filter that was clicked; null, or one the layer has not, for the first in the list.</summary>
    public required int? Asked { get; init; }

    public required Expression<Func<int>> PickEpisode { get; init; }
    public required Expression<Func<int>> PickStep { get; init; }
    public required Expression<Func<int?>> PickFilter { get; init; }

    /// <param name="choose">Told the filter the page is about before each time it is shown, so that one is marked.</param>
    public void Fill(ToolRun run, Action<int> choose)
    {
        if (Facts.Needed(Layer, Output.Action) is null || Facts.Places(Layer) is null) Show(run, choose);
        Facts.WorkOutNeeded(Layer, Output.Action, run);
        Facts.WorkOutPlaces(Layer, run);
        Show(run, choose);
    }

    void Show(ToolRun run, Action<int> choose)
    {
        var grid = new FilterGrid(_answers, Facts.Needed(Layer, Output.Action), Order, Output);
        int filter = Asked is { } asked && asked >= 0 && asked < _answers.Count ? asked : grid.Filters[0];
        choose(filter);
        var card = new FilterCard(Output, Recording, Layer, Pictures);
        run.Show(new Column([
            .. RecordingNotes.Of(Output.Model, Recording),
            EpisodeCard.Of(Recording, Recording.Episodes, Step, PickEpisode, StepsToPick()),
            new Row([grid.Of(PickFilter), card.Of(filter, Step, _answers[filter], Facts.Places(Layer)?.Of(filter), _pass, Memory)]) { Shares = [3, 2] },
        ]));
    }

    PictureStrip StepsToPick() =>
        new PictureStrip([.. Step.Episode.Steps.Select(step => new PictureItem(Pictures.Of(step), StepPictures.LabelOf(step)))]).Picks(PickStep, item => item + 1);
}
