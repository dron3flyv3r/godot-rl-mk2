using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace GodotRL.Tools.BuiltIn;

/// <summary>The page for several recordings: what differs from the chosen one, and the numbers beside each other.</summary>
sealed class ComparedPage(IReadOnlyList<PlayedEpisodes> all, IReadOnlyList<PlayMeasure> measures, ToolRun prepared)
{
    static readonly EpisodeEnding[] Endings = [EpisodeEnding.Success, EpisodeEnding.Failure, EpisodeEnding.Draw, EpisodeEnding.Ended];

    /// <summary>These take a moment and are the same whatever is compared.</summary>
    readonly IReadOnlyList<Card> _ranges = [.. measures.Select((measure, i) => RangesOf(measure, i, all, measures.Count, prepared))];
    readonly PlayDifferences _differences = new();
    readonly IReadOnlyList<Card> _actions = new ActionUse(all).Cards();

    public Column Of(PlayedEpisodes compared, CancellationToken cancellation) => new([
        .. PlayNotes.Of(all),
        Differs(compared, cancellation),
        .. _ranges.Count == 0 ? [] : (Result[])[
            new Row(_ranges),
            new Text("The dot is what was measured. The line is where the true value most likely is (95%). It gets shorter with more episodes.", TextTone.Note),
        ],
        new Row([new Column(_actions), HowTheyEnded()]) { Shares = [3, 2] },
    ]);

    Result Differs(PlayedEpisodes compared, CancellationToken cancellation)
    {
        if (!compared.IsEnough) return PlayComparison.TooFew(compared);
        var comparison = new PlayComparison(measures, compared, (measure, other) => _differences.Between(measure, other, compared, cancellation));
        return new Card("What differs", new Column([.. all.Where(played => played != compared).SelectMany(comparison.With)])) { Hint = $"from {compared.Name}" };
    }

    static Card RangesOf(PlayMeasure measure, int place, IReadOnlyList<PlayedEpisodes> all, int count, ToolRun run)
    {
        run.Report((double)place / count, $"Working out how sure it is: {measure.Label}");
        return new Card(measure.Label, new Ranges([.. all.Select(played => Measured(measure, played, run.Cancellation))], measure.Format)) { Hint = measure.Unit };
    }

    /// <summary>One without an ended episode keeps its row, and so the others their colours. One with few has a dot without a line.</summary>
    static MeasuredValue Measured(PlayMeasure measure, PlayedEpisodes played, CancellationToken cancellation)
    {
        if (played.Ended.Count == 0) return new MeasuredValue(played.Name, float.NaN, float.NaN, float.NaN);
        float value = (float)measure.ValueOf(played);
        if (played.Ended.Count < measure.EnoughForInterval) return new MeasuredValue(played.Name, value, float.NaN, float.NaN);
        var likely = measure.MostLikely(played, cancellation);
        return new MeasuredValue(played.Name, value, (float)likely.Low, (float)likely.High);
    }

    Card HowTheyEnded()
    {
        var bars = new Shares([.. all.Select(played => new ShareRow(played.Name, [.. Endings.Select(ending => new SharePart(ending.Word(), played.CountOf(ending), ending.Tone()))]))]);
        string[] notes = [
            .. all.Any(played => played.CountOf(EpisodeEnding.Ended) > 0) ? ["\"Ended\" is an episode that reached Max Decisions, or that the game ended without a result."] : (string[])[],
            .. all.Any(played => played.Unfinished > 0) ? ["Episodes that did not end do not count."] : (string[])[],
        ];
        return new Card("How episodes ended", notes.Length == 0 ? bars : Result.Column(bars, new Text(string.Join(" ", notes), TextTone.Note)));
    }
}
