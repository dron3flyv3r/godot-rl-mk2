using System.Linq;
using System.Threading;
using GodotRL.Statistics;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A measure that is the mean of one number for each episode.</summary>
public abstract class MeanPlayMeasure : PlayMeasure
{
    /// <summary>What this episode counts for.</summary>
    public abstract float ValueOf(RecordedEpisode episode);

    /// <summary>The word after a value in a sentence ("steps"); empty for none.</summary>
    protected virtual string Noun => "";

    /// <summary>How many digits its values are read with.</summary>
    protected virtual int Digits => NumberWords.UsualDigits;

    internal sealed override double ValueOf(PlayedEpisodes played) => played.Ended.Average(episode => (double)ValueOf(episode));
    internal sealed override Interval MostLikely(PlayedEpisodes played, CancellationToken cancellation) => Bootstrap.OfMean(ValuesOf(played), cancellation);
    internal sealed override Interval Difference(PlayedEpisodes played, PlayedEpisodes other, CancellationToken cancellation) =>
        Bootstrap.OfDifference(ValuesOf(played), ValuesOf(other), cancellation);

    /// <summary>The bootstrap's 95% are 92% with ten values, 89% with five and 64% with two.</summary>
    internal sealed override int EnoughForInterval => 10;

    internal sealed override string About(PlayedEpisodes played) => Unit;
    internal sealed override string Write(double value, int digits = NumberWords.UsualDigits) => NumberWords.Of(value, digits - NumberWords.UsualDigits + Digits);
    internal sealed override string WithNoun(string written) => Noun.Length > 0 ? $"{written} {Noun}" : written;

    internal sealed override string WriteDifference(double from, double to) => WithNoun(NumberWords.FromTo(Write, from, to));

    float[] ValuesOf(PlayedEpisodes played) => [.. played.Ended.Select(ValueOf)];
}
