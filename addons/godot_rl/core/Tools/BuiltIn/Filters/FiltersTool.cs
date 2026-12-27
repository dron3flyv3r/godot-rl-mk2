using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GodotRL.NN.Layers;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What each filter of an image layer answers to a recorded picture, how much the action needs it, and what it looks for.</summary>
[RLTool("filters", Name = "Filters", Summary = "What the image layers react to", Group = typeof(Explain))]
public sealed class FiltersTool : RLTool
{
    const string NoImageLayers = "This model has no image layers. The tool needs a model with Conv2D layers.";

    readonly Dictionary<string, StepPictures> _pictures = [];
    FilterFacts? _facts;
    EpisodeMemory? _memory;

    [Input, WithLayers(NoImageLayers, typeof(Conv2DLayer))] public required ModelNetwork Model { get; init; }
    [Input] public required Recording Recording { get; init; }

    [Option(Look = OptionLook.Buttons), OnlyLayers(typeof(Conv2DLayer))] public required LayerRef Layer { get; set; }
    [Option(Label = "Sort by", Look = OptionLook.Buttons)] public FilterOrder SortBy { get; set; }
    [Option] public required ActionRef Action { get; set; }
    [Option(Hidden = true)] public int Episode { get; set; } = 1;
    [Option(Hidden = true)] public int Step { get; set; } = 1;

    /// <summary>Null for the first one shown.</summary>
    [Option(Hidden = true)] public int? Filter { get; set; }

    protected internal override Availability Check() => RecordingNotes.Check(Model, Recording);

    protected internal override Task Prepare(ToolRun run)
    {
        _facts = new FilterFacts(Model, Recording);
        _memory = new EpisodeMemory(Model, Recording);
        return Task.CompletedTask;
    }

    protected internal override void Arrange(OptionForm form)
    {
        if (Recording.Actions.Branches.Count == 1) form.Hide(() => Action);
    }

    protected internal override Task Run(ToolRun run)
    {
        var step = ShownStep.Find(Recording.Episodes, Episode, Step);
        (Episode, Step) = (step.Episode.Number, step.Number);
        new FiltersPage(Model, Recording, Layer, Action, step, _memory!.Before(step, run.Cancellation))
        {
            Pictures = PicturesOf(Layer),
            Facts = _facts!,
            Order = SortBy,
            Asked = Filter,
            PickEpisode = () => Episode,
            PickStep = () => Step,
            PickFilter = () => Filter,
        }.Fill(run, filter => Filter = filter);
        return Task.CompletedTask;
    }

    /// <summary>The picture the layer looks at; the first one when several meet before it.</summary>
    StepPictures PicturesOf(LayerRef layer)
    {
        if (_pictures.TryGetValue(layer.Id, out var pictures)) return pictures;
        var input = ReceptiveField.Of(Model, layer)?.Input ?? Recording.Observations.Inputs.First(ObservationKinds.IsPicture);
        return _pictures[layer.Id] = new StepPictures(Recording, input);
    }
}
