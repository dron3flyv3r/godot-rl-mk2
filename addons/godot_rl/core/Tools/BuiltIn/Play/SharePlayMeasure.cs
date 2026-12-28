using System.Linq;
using System.Threading;
using GodotRL.Keys;
using GodotRL.Statistics;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A measure that is the share of the episodes in which something happened.</summary>
public abstract class SharePlayMeasure : PlayMeasure
{
    const string All = "100";

    /// <summary>Whether it happened in this episode.</summary>
    public abstract bool Counts(RecordedEpisode episode);

    public sealed override string Unit => "share of the episodes";
    public sealed override MetricFormat Format => MetricFormat.Percent;

    internal sealed override double ValueOf(PlayedEpisodes played) => ShareIn(played).Share;
    internal sealed override Interval MostLikely(PlayedEpisodes played, CancellationToken cancellation) => ShareIn(played).MostLikely();
    internal sealed override Interval Difference(PlayedEpisodes played, PlayedEpisodes other, CancellationToken cancellation) => ShareIn(played).Minus(ShareIn(other));

    /// <summary>Wilson's interval holds for any number.</summary>
    internal sealed override int EnoughForInterval => 1;

    internal sealed override string About(PlayedEpisodes played) => $"{ShareIn(played).Hits:N0} of {ShareIn(played).Count:N0}";
    internal sealed override string Write(double value, int digits = NumberWords.UsualDigits) => $"{Points(value, digits)}%";

    /// <summary>Points, as "5%" could be read as a part of the share itself.</summary>
    internal sealed override string WriteDifference(double from, double to) => $"{NumberWords.FromTo(Points, from, to)} percentage points";

    /// <summary>A whole percent, unless two would read the same, or almost all would read as all.</summary>
    static string Points(double value, int digits)
    {
        string whole = NumberWords.Of(value * 100, digits - 1);
        return value < 1 && whole == All ? NumberWords.Of(value * 100, digits) : whole;
    }

    Proportion ShareIn(PlayedEpisodes played) => new(played.Ended.Count(Counts), played.Ended.Count);
}
