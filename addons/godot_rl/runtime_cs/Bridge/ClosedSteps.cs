using System;
using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// The steps that closed this tick, one entry per closed step, as typed columns. Owned by the stepper, cleared each
/// tick, capacity kept (no allocation after warm-up).
/// </summary>
internal sealed class ClosedSteps
{
    SourceTotal[] _sources = new SourceTotal[16];
    int _sourceCount;

    /// <summary>Group index of each closed step's agent.</summary>
    public List<int> Agents { get; } = new();
    public List<float> Rewards { get; } = new();
    public List<StepOutcome> Outcomes { get; } = new();
    /// <summary>One observation per ended step (terminated or truncated), in order; empty for continued steps.</summary>
    public List<float> FinalObservations { get; } = new();
    /// <summary>The episodes that ended with these steps; <c>Agent</c> is the group index.</summary>
    public List<EpisodeSummary> Episodes { get; } = new();

    /// <summary>The teams paid a reward as a whole since the last tick (instance ids), and how much.</summary>
    public List<(long Team, float Amount)> TeamRewards { get; } = new();

    /// <summary>An ended episode whose source totals live in this buffer until the next <see cref="Clear"/>.</summary>
    public void AddEpisode(int agent, float reward, int length, EpisodeResult result, StageRef stage, TableVersion version,
        ReadOnlySpan<SourceTotal> sources)
    {
        if (_sourceCount + sources.Length > _sources.Length)
            Array.Resize(ref _sources, Math.Max(_sources.Length * 2, _sourceCount + sources.Length));
        sources.CopyTo(_sources.AsSpan(_sourceCount));
        var totals = new ReadOnlyMemory<SourceTotal>(_sources, _sourceCount, sources.Length);
        _sourceCount += sources.Length;
        Episodes.Add(new EpisodeSummary(agent, reward, length, result, stage, version, totals));
    }

    public void Clear()
    {
        Agents.Clear();
        Rewards.Clear();
        Outcomes.Clear();
        FinalObservations.Clear();
        Episodes.Clear();
        TeamRewards.Clear();
        _sourceCount = 0;
    }
}
