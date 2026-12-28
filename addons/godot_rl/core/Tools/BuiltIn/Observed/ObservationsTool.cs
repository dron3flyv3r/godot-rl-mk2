using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Whether something is wrong with what the agent sees: how each value is spread over its range in a recorded game, and what looks wrong about it.</summary>
[RLTool("observations", Name = "Observations", Summary = "What the agent saw, and what is wrong with it", Group = typeof(Inspect))]
public sealed class ObservationsTool : RLTool
{
    const int NotChosen = -1;

    ObservationsPage? _page;
    IReadOnlyList<Observed> _rows = [];

    [Input] public required Recording Recording { get; init; }

    /// <summary>The chosen row, by its <see cref="Observed.Place"/>.</summary>
    [Option(Hidden = true)] public int Row { get; set; } = NotChosen;
    [Option(Hidden = true)] public int Episode { get; set; } = 1;

    protected internal override Task Prepare(ToolRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        _rows = ObservedRows.Of(Recording, run);
        _page = new ObservationsPage(Recording, _rows, ObservationFinding.In(_rows)) { PickRow = () => Row, PickEpisode = () => Episode };
        return Task.CompletedTask;
    }

    protected internal override Task Run(ToolRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var chosen = _rows.FirstOrDefault(row => row.Place == Row) ?? _page!.First;
        Row = chosen.Place;
        var episode = ShownStep.Find(Recording.Episodes, Episode, 1).Episode;
        Episode = episode.Number;
        run.Show(_page!.Of(chosen, episode));
        return Task.CompletedTask;
    }
}
