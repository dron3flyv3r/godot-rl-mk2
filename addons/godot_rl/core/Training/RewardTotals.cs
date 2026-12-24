using System.Collections.Generic;
using GodotRL.Keys;

namespace GodotRL.Training;

/// <summary>
/// What each reward source paid in the episodes since the last update. A source stays listed once it has paid, so an
/// episode or an update in which it pays nothing counts as 0.
/// </summary>
internal sealed class RewardTotals
{
    readonly List<RewardSource> _sources = [];
    readonly List<double> _sums = [];

    /// <summary>Every source that has paid in this run, in the order of their first payment.</summary>
    public IReadOnlyList<RewardSource> Sources => _sources;

    public void Add(in EpisodeSummary episode)
    {
        foreach (var (source, total) in episode.Sources.Span)
        {
            int index = _sources.IndexOf(source);
            if (index < 0)
            {
                index = _sources.Count;
                _sources.Add(source);
                _sums.Add(0);
            }
            _sums[index] += total;
        }
    }

    /// <summary>Each source's mean over <paramref name="episodes"/> as its <c>reward/&lt;name&gt;</c> metric.</summary>
    public void MeanInto(MetricFrame frame, int episodes)
    {
        for (int i = 0; i < _sources.Count; i++) frame.Record(_sources[i].Metric, (float)(_sums[i] / episodes));
    }

    public void ClearSums()
    {
        for (int i = 0; i < _sums.Count; i++) _sums[i] = 0;
    }
}
