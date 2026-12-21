using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Curriculum;

/// <summary>
/// What a controller sees at an update: episodes (with their behavior) and metrics since the last one (current table
/// only), steps per behavior.
/// An episode's <see cref="EpisodeSummary.Sources"/> stay valid until the context is cleared after the update.
/// </summary>
public sealed class CurriculumContext
{
    readonly List<EpisodeSummary> _episodes = new();
    readonly List<string> _episodeBehaviors = new();
    readonly MetricFrame _metrics = new();
    readonly Dictionary<string, long> _steps = new(StringComparer.Ordinal);
    SourceTotal[] _sources = new SourceTotal[64];
    int _sourceCount;

    public CurriculumContext() { }
    public IReadOnlyList<EpisodeSummary> Episodes => _episodes;
    /// <summary>The behavior each of <see cref="Episodes"/> came from, at the same index.</summary>
    public IReadOnlyList<string> EpisodeBehaviors => _episodeBehaviors;
    public MetricFrame Metrics => _metrics;
    /// <summary>The largest total over behaviors (one behavior: its total).</summary>
    public long Steps { get; private set; }
    /// <summary>Total steps per behavior, kept by the driver from each session's <c>Join</c> and <c>AfterUpdate</c>.</summary>
    public IReadOnlyDictionary<string, long> StepsByBehavior => _steps;

    public void Add(string behavior, in EpisodeSummary episode)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        var sources = episode.Sources.Span;
        if (_sourceCount + sources.Length > _sources.Length)
        {
            _sources = new SourceTotal[Math.Max(_sources.Length * 2, sources.Length)];
            _sourceCount = 0;
        }
        var kept = _sources.AsMemory(_sourceCount, sources.Length);
        sources.CopyTo(kept.Span);
        _sourceCount += sources.Length;
        _episodes.Add(episode with { Sources = kept });
        _episodeBehaviors.Add(behavior);
    }

    public void Add(Metric metric, float value) => _metrics.Record(metric, value);

    public void SetSteps(string behavior, long totalSteps)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        _steps[behavior] = totalSteps;
        long largest = 0;
        foreach (var steps in _steps.Values) largest = Math.Max(largest, steps);
        Steps = largest;
    }

    public void Clear()
    {
        _episodes.Clear();
        _episodeBehaviors.Clear();
        _metrics.Clear();
        _sourceCount = 0;
    }
}
