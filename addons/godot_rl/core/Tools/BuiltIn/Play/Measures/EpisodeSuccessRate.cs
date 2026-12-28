using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How often the agent did what the game asks. One that ended without a result did not.</summary>
public sealed class EpisodeSuccessRate : SharePlayMeasure
{
    public override string Id => "success_rate";
    public override string Label => "Success rate";
    public override int Order => 10;
    public override string More => "Higher success rate";
    public override string Less => "Lower success rate";

    /// <summary>A game that never says how an episode went has no success rate, which is not the same as one of 0%.</summary>
    public override bool IsGiven(IReadOnlyList<PlayedEpisodes> all)
    {
        ArgumentNullException.ThrowIfNull(all);
        return all.Any(played => played.Ended.Any(episode => episode.Ending != EpisodeEnding.Ended));
    }

    public override bool Counts(RecordedEpisode episode)
    {
        ArgumentNullException.ThrowIfNull(episode);
        return episode.Ending == EpisodeEnding.Success;
    }
}
