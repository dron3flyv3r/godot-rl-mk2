using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>One decision of an agent. What it saw is read through the recording: <see cref="Recording.Rows"/>, <see cref="Recording.Observation"/>, <see cref="Recording.Values"/>.</summary>
public sealed class RecordedStep
{
    readonly float[] _action;

    internal RecordedStep(RecordedEpisode episode, int number, byte[] packed, byte[] mask, float[] action)
    {
        Episode = episode;
        Number = number;
        Packed = packed;
        Mask = mask;
        _action = action;
    }

    public RecordedEpisode Episode { get; }

    /// <summary>The place in the episode, from 1.</summary>
    public int Number { get; }

    /// <summary>What the agent did, in agent units, in the order of the actions' <see cref="Actions.ActionLayout.Slots"/>.</summary>
    public IReadOnlyList<float> Action => _action;

    /// <summary>What this action earned; null when the recording stopped before it was known.</summary>
    public float? Reward { get; internal set; }

    /// <summary>The observation as the file has it: images as bytes.</summary>
    internal byte[] Packed { get; }

    /// <summary>See <see cref="RecordedMask"/>.</summary>
    internal byte[] Mask { get; }
}
