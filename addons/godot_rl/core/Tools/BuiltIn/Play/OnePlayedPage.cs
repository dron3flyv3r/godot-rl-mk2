using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The page for one recording: how well the model plays, and its episodes, the worst first.</summary>
sealed class OnePlayedPage(PlayedEpisodes played, IReadOnlyList<PlayMeasure> measures, CancellationToken prepared)
{
    readonly IReadOnlyList<RecordedEpisode> _worstFirst = [.. played.Ended.OrderBy(PlayedEpisodes.RewardOf).ThenBy(episode => episode.Number)];
    readonly IReadOnlyList<Card> _numbers = played.Ended.Count == 0 ? [] : [.. measures.Select(measure => NumberOf(measure, played, prepared))];
    readonly IReadOnlyList<Card> _actions = new ActionUse([played]).Cards();

    public required Expression<Func<int>> PickEpisode { get; init; }

    /// <summary>The episode with this number; the worst when there is none.</summary>
    public RecordedEpisode? Find(int number) => _worstFirst.FirstOrDefault(episode => episode.Number == number) ?? _worstFirst.FirstOrDefault();

    public Column Of(RecordedEpisode? chosen) => chosen is null
        ? new Column([new Text("No episode ended in this recording, so there is nothing to count. Record for longer, or see why episodes never end.", TextTone.Warning), .. _actions])
        : new Column([
            .. PlayNotes.Of([played]),
            new Row(_numbers),
            new Row([EpisodesOf(), new Column([RewardIn(chosen), .. _actions])]) { Shares = [3, 4] },
        ]);

    static Card NumberOf(PlayMeasure measure, PlayedEpisodes played, CancellationToken cancellation)
    {
        string about = measure.About(played);
        if (played.Ended.Count >= measure.EnoughForInterval && measure.MostLikely(played, cancellation) is { IsFinite: true } likely && likely.Low < likely.High)
        {
            about += $" · most likely {NumberWords.FromTo(measure.Write, likely.Low, likely.High)}";
        }
        return new Card(measure.Label, new BigNumber(measure.Write(measure.ValueOf(played)), about));
    }

    Card EpisodesOf() => new("Episodes", new Table<RecordedEpisode>(_worstFirst,
            ("Episode", episode => episode.Number), ("Ended", episode => new TableCell(episode.Ending.Word(), episode.Ending.Tone())),
            ("Steps", episode => episode.Steps.Count), ("Reward", episode => PlayedEpisodes.RewardOf(episode)))
        .Picks(PickEpisode, episode => episode.Number))
    {
        Hint = $"{played.Ended.Count.ToString("N0", CultureInfo.InvariantCulture)}, lowest reward first",
    };

    static Card RewardIn(RecordedEpisode episode)
    {
        var soFar = new float[episode.Steps.Count];
        double sum = 0;
        for (int i = 0; i < soFar.Length; i++) soFar[i] = (float)(sum += episode.Steps[i].Reward ?? 0f);
        return new Card($"Episode {episode.Number}", new LineChart(new Series("reward so far", [.. episode.Steps.Select(step => (float)step.Number)], soFar)) { XLabel = "step" })
        {
            Hint = "reward so far, step by step",
        };
    }
}
