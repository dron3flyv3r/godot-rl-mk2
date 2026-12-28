using System.Collections.Generic;
using System.Threading;
using GodotRL.Statistics;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How far apart two models most likely are. With many episodes that takes seconds, so each pair is worked out once.</summary>
sealed class PlayDifferences
{
    readonly Dictionary<(PlayMeasure, PlayedEpisodes, PlayedEpisodes), Interval> _known = [];

    public Interval Between(PlayMeasure measure, PlayedEpisodes played, PlayedEpisodes other, CancellationToken cancellation)
    {
        if (!_known.TryGetValue((measure, played, other), out var difference))
            _known[(measure, played, other)] = difference = measure.Difference(played, other, cancellation);
        return difference;
    }
}
