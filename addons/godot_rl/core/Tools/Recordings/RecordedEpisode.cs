using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>One agent's steps from its start, or from the start of the recording, to its end. An episode has at least one step.</summary>
public sealed class RecordedEpisode
{
    readonly List<RecordedStep> _steps = [];

    internal RecordedEpisode(int number, int agent) => (Number, Agent) = (number, agent);

    /// <summary>The place in the recording by first step, from 1.</summary>
    public int Number { get; }

    /// <summary>Which of the scene's agents it was, from 0.</summary>
    public int Agent { get; }

    public EpisodeEnding Ending { get; internal set; } = EpisodeEnding.Unfinished;

    public IReadOnlyList<RecordedStep> Steps => _steps;

    internal void Add(byte[] packed, byte[] mask, float[] action) => _steps.Add(new RecordedStep(this, _steps.Count + 1, packed, mask, action));

    internal void Add(byte[] packed, byte[] mask, float[] action, float? reward)
    {
        Add(packed, mask, action);
        _steps[^1].Reward = reward;
    }

    internal void Reward(float reward)
    {
        if (_steps.Count > 0) _steps[^1].Reward = reward;
    }
}
