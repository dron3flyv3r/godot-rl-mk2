using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>One recording as Play results counts it: only the episodes that ended, as a cut-off one has no result, no whole reward and no length.</summary>
public sealed class PlayedEpisodes
{
    /// <summary>With fewer, only a very large difference shows, and one odd episode changes everything.</summary>
    public const int EnoughToCompare = 20;

    internal PlayedEpisodes(Recording recording, string name, int place)
    {
        ArgumentNullException.ThrowIfNull(recording);
        (Recording, Name, Place) = (recording, name, place);
        CutOff = recording.Episodes.GroupBy(episode => episode.Agent).Count(ofAgent => ofAgent.Last().Ending == EpisodeEnding.Unfinished);
        Ended = [.. recording.Episodes.Where(episode => episode.Ending != EpisodeEnding.Unfinished)];
    }

    public Recording Recording { get; }

    /// <summary>The model that played, as the page calls it.</summary>
    public string Name { get; }

    /// <summary>Its place on the page, from 0, which gives its colour.</summary>
    public int Place { get; }

    public IReadOnlyList<RecordedEpisode> Ended { get; }
    public int Unfinished => Recording.Episodes.Count - Ended.Count;

    /// <summary>Of the unfinished ones, those that may have been running when the recording stopped: at most the last of each agent.</summary>
    public int CutOff { get; }

    /// <summary>Of the unfinished ones, those whose agent was removed from the game: another episode has its number later.</summary>
    public int LeftBehind => Unfinished - CutOff;

    public bool IsEnough => Ended.Count >= EnoughToCompare;

    public int CountOf(EpisodeEnding ending) => Ended.Count(episode => episode.Ending == ending);

    /// <summary>All an episode earned.</summary>
    public static float RewardOf(RecordedEpisode episode)
    {
        ArgumentNullException.ThrowIfNull(episode);
        return (float)episode.Steps.Sum(step => (double)(step.Reward ?? 0f));
    }
}
