using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GodotRL.Discovery;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How well a model plays, from a recording of its games. With several recordings, what one model does differently from another, as far as the episodes can show it.</summary>
[RLTool("play_results", Name = "Play results", Summary = "How well a model plays, and what another does differently", Group = typeof(Compare))]
public sealed class PlayResultsTool : RLTool
{
    IReadOnlyList<PlayedEpisodes> _all = [];
    OnePlayedPage? _one;
    ComparedPage? _several;

    [Input(StartsWith = 1)] public required IReadOnlyList<Recording> Recordings { get; init; }

    [Option(Label = "Compared with", Look = OptionLook.Buttons, Help = "The page says what the other models do differently from this one.")]
    public required Recording ComparedWith { get; set; }

    [Option(Hidden = true)] public int Episode { get; set; }

    protected internal override void Arrange(OptionForm form)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (Recordings.Count == 1) form.Hide(() => ComparedWith);
    }

    protected internal override Task Prepare(ToolRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var recordings = RecordingOptionKind.InOrder(Recordings);
        var names = RecordingOptionKind.NamesOf(recordings);
        _all = [.. recordings.Select((recording, i) => new PlayedEpisodes(recording, names[i], i))];
        var played = _all.Where(one => one.Ended.Count > 0).ToArray();
        PlayMeasure[] measures = [.. Catalog<PlayMeasure>.All.Where(measure => played.Length > 0 && measure.IsGiven(played)).OrderBy(measure => measure.Order)];
        if (_all.Count == 1) _one = new OnePlayedPage(_all[0], measures, run.Cancellation) { PickEpisode = () => Episode };
        else _several = new ComparedPage(_all, measures, run);
        return Task.CompletedTask;
    }

    protected internal override Task Run(ToolRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (_one is not null)
        {
            var chosen = _one.Find(Episode);
            Episode = chosen?.Number ?? 0;
            run.Show(_one.Of(chosen));
        }
        else run.Show(_several!.Of(_all.First(played => played.Recording == ComparedWith), run.Cancellation));
        return Task.CompletedTask;
    }
}
