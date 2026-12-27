using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Which of the things an agent observes made it act as it did: at one step of a recorded game, over an episode and over all of it.</summary>
[RLTool("input_attribution", Name = "Input attribution", Summary = "Which inputs drive each action", Group = typeof(Explain))]
public class InputAttributionTool : RLTool
{
    Recording? _recording;
    StepStore? _store;
    IReadOnlyList<StepPictures> _pictures = [];
    ModelNumbers? _numbers;
    EpisodeMemory? _memory;
    Explanations? _explanations;

    [Input] public required ModelNetwork Model { get; init; }
    [Input] public required Recording Recording { get; init; }

    [Option] public required ActionRef Action { get; set; }
    [Option(Label = "Picture method"), ForPictures] public required AttributionMethod PictureMethod { get; set; }
    [Option(Label = "Number method"), ForNumbers] public required AttributionMethod NumberMethod { get; set; }
    [Option(Label = "Show as", Look = OptionLook.Buttons)] public PictureLook ShowAs { get; set; }
    [Option(Label = "Rows", Look = OptionLook.Buttons)] public RowsBy Rows { get; set; }
    [Option(Label = "Ended", Help = "Offers only the episodes that ended this way.")] public EndedFilter Ended { get; set; }
    [Option(Hidden = true)] public int Episode { get; set; } = 1;
    [Option(Hidden = true)] public int Step { get; set; } = 1;

    /// <summary>How many values of explained steps are kept.</summary>
    internal virtual long MostKeptValues => StepStore.UsualValues;

    protected internal override Availability Check() => RecordingNotes.Check(Model, Recording);

    protected internal override Task Prepare(ToolRun run)
    {
        _recording = Recording.ReadBy(Model);
        _pictures = [.. _recording.Observations.Inputs.Where(ObservationKinds.IsPicture).Select(input => new StepPictures(_recording, input))];
        _numbers = new ModelNumbers(_recording.Observations);
        _memory = new EpisodeMemory(Model, _recording);
        _store = new StepStore(MostKeptValues);
        _explanations = new Explanations(Model, _recording, _memory, _store);
        return Task.CompletedTask;
    }

    protected internal override void Arrange(OptionForm form)
    {
        if (_pictures.Count == 0)
        {
            form.Hide(() => PictureMethod);
            form.Hide(() => ShowAs);
        }
        if (_numbers!.Inputs.Count == 0) form.Hide(() => NumberMethod);
        if (_numbers.Rows(RowsBy.EachValue).Count == _numbers.Rows(RowsBy.Observations).Count) form.Hide(() => Rows);
        if (Recording.Episodes.Select(episode => episode.Ending).Distinct().Count() == 1) form.Hide(() => Ended);
    }

    protected internal override Task Run(ToolRun run)
    {
        var episodes = Ended.Of(_recording!);
        if (episodes.Count == 0)
        {
            run.Show(Result.Column([.. RecordingNotes.Of(Model, _recording!), new Text("No episode of this recording ended that way.")]));
            return Task.CompletedTask;
        }
        var step = ShownStep.Find(episodes, Episode, Step);
        (Episode, Step) = (step.Episode.Number, step.Number);
        var page = new AttributionPage
        {
            Output = ExplainedOutput.Of(Model, Action),
            Recording = _recording!,
            Store = _store!,
            Episodes = episodes,
            Step = step,
            Memory = _memory!.Before(step, run.Cancellation),
            Pictures = [.. _pictures.Select(input => new PicturePart(input, _explanations!.Of(PictureMethod, Action, input), ShowAs, Action.Label) { IsOnly = _pictures.Count == 1 })],
            Numbers = _numbers!.Inputs.Count == 0 ? null
                : new NumberPart(_numbers, _explanations!.Of(NumberMethod, Action, _numbers), _recording!, ExplainedOutput.Of(Model, Action), Rows),
            PickEpisode = () => Episode,
            PickStep = () => Step,
        };
        page.Fill(run);
        return Task.CompletedTask;
    }
}
