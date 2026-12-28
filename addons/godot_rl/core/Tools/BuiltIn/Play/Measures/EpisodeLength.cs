using System;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How many decisions an episode took.</summary>
public sealed class EpisodeLength : MeanPlayMeasure
{
    public override string Id => "length";
    public override string Label => "Length";
    public override int Order => 30;
    public override string Unit => "steps per episode";
    public override string More => "Longer episodes";
    public override string Less => "Shorter episodes";
    protected override string Noun => "steps";
    protected override int Digits => 2;

    public override float ValueOf(RecordedEpisode episode)
    {
        ArgumentNullException.ThrowIfNull(episode);
        return episode.Steps.Count;
    }
}
