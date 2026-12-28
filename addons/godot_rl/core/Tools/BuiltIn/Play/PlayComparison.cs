using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Statistics;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What a model does differently from the one it is compared with, as far as their episodes can show it.</summary>
sealed class PlayComparison(IReadOnlyList<PlayMeasure> measures, PlayedEpisodes compared, Func<PlayMeasure, PlayedEpisodes, Interval> difference)
{
    /// <summary>The name of the other model and what differs. It never says "better": whether shorter episodes are, the game decides.</summary>
    public IEnumerable<Result> With(PlayedEpisodes other)
    {
        yield return new SeriesTitle(other.Place, other.Name);
        if (!other.IsEnough)
        {
            yield return TooFew(other);
            yield break;
        }
        var all = measures.Select(measure => (Measure: measure, Between: difference(measure, other))).ToArray();
        var known = all.Where(one => one.Between.IsFinite).ToLookup(one => !one.Between.Contains(0), one => one);
        foreach (var (measure, between) in known[true])
            yield return new Text(Sentence(measure, other, between.Low, between.High));
        if (known[false].Any())
            yield return new Text($"{Listed([.. known[false].Select(one => one.Measure.Label)])}: no difference that these episodes can show.", TextTone.Note);
        if (all.Any(one => !one.Between.IsFinite))
            yield return new Text($"{Listed([.. all.Where(one => !one.Between.IsFinite).Select(one => one.Measure.Label)])}: not compared, as it is not a number in some episodes.", TextTone.Warning);
    }

    public static Text TooFew(PlayedEpisodes played) => new(
        $"Only {NumberWords.Count(played.Ended.Count, "episode", "episodes")} of {played.Name} ended. That is too few to compare: record at least {PlayedEpisodes.EnoughToCompare} for each model.",
        TextTone.Warning);

    string Sentence(PlayMeasure measure, PlayedEpisodes other, double low, double high)
    {
        var (now, before) = NumberWords.Apart(measure.Write, measure.ValueOf(other), measure.ValueOf(compared));
        double from = Math.Min(Math.Abs(low), Math.Abs(high)), to = Math.Max(Math.Abs(low), Math.Abs(high));
        return $"{(low > 0 ? measure.More : measure.Less)}: {measure.WithNoun(now)}, not {before}. The difference is most likely {measure.WriteDifference(from, to)}.";
    }

    /// <summary>"Success rate and reward": only the first with a capital letter.</summary>
    static string Listed(IReadOnlyList<string> labels) => NumberWords.List([.. labels.Select((label, i) => i == 0 ? label : char.ToLowerInvariant(label[0]) + label[1..])]);
}
