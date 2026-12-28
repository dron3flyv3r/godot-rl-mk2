using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What a reader must know about the recordings to not misread the numbers: one short line each.</summary>
static class PlayNotes
{
    /// <summary>One episode in five: above that, the ones that count are clearly shorter than the model's usual ones.</summary>
    const double ManyCutOff = 0.2;

    public static IEnumerable<Text> Of(IReadOnlyList<PlayedEpisodes> all) => [
        .. DifferentScenes(all), .. all.SelectMany(ManyWereCutOff), .. all.SelectMany(AgentsWereRemoved), .. all.SelectMany(RewardIsNoNumber),
        .. HasNoResults(all), .. all.SelectMany(PlayedAgainstEachOther),
    ];

    static IEnumerable<Text> DifferentScenes(IReadOnlyList<PlayedEpisodes> all)
    {
        string[] scenes = [.. all.Select(played => played.Recording.Scene).Distinct()], names = [.. scenes.Select(scene => scene[(scene.LastIndexOf('/') + 1)..])];
        if (scenes.Length > 1)
            yield return new Text($"These recordings are of different scenes ({NumberWords.List(names.Distinct().Count() == names.Length ? names : scenes)}), so a difference may come from the scene and not from the model.", TextTone.Warning);
    }

    /// <summary>A long episode is more likely to be running still when the recording stops, so the ones that ended are the short ones. One cut-off episode is how every short recording ends.</summary>
    static IEnumerable<Text> ManyWereCutOff(PlayedEpisodes played)
    {
        if (played.Ended.Count > 0 && played.CutOff > 1 && played.CutOff >= ManyCutOff * played.Recording.Episodes.Count)
            yield return new Text($"{played.CutOff} of {NumberWords.Count(played.Recording.Episodes.Count, "episode", "episodes")} of {played.Name} were cut off when the recording stopped. Long episodes are cut off "
                + "more often, so the numbers lean towards short ones. Stop the recording after a number of episodes to avoid that.", TextTone.Warning);
    }

    static IEnumerable<Text> AgentsWereRemoved(PlayedEpisodes played)
    {
        if (played.LeftBehind > 0)
            yield return new Text($"{NumberWords.Count(played.LeftBehind, "episode", "episodes")} of {played.Name} never ended, because the game removed the agent. {(played.LeftBehind == 1 ? "It does" : "They do")} not count. "
                + "End an agent's episode before you remove it.", TextTone.Warning);
    }

    static IEnumerable<Text> RewardIsNoNumber(PlayedEpisodes played)
    {
        int count = played.Ended.Count(episode => !float.IsFinite(PlayedEpisodes.RewardOf(episode)));
        if (count > 0)
            yield return new Text($"The reward of {NumberWords.Count(count, "episode", "episodes")} of {played.Name} is not a number (NaN or infinite). Look for a division by zero where the game works it out.", TextTone.Warning);
    }

    /// <summary>Beside a recording with results, one without any reads as a model that always fails.</summary>
    static IEnumerable<Text> HasNoResults(IReadOnlyList<PlayedEpisodes> all)
    {
        var without = all.Where(played => played.Ended.Count > 0 && played.CountOf(EpisodeEnding.Ended) == played.Ended.Count).ToArray();
        return without.Length == all.Count(played => played.Ended.Count > 0) ? []
            : without.Select(played => new Text($"No episode of {played.Name} ended with a result. Either it always ran out of time, or its game gave no results then, and its success rate says nothing.", TextTone.Warning));
    }

    /// <summary>In a match, one agent's win is the other's loss, so a model that plays both sides always wins half.</summary>
    static IEnumerable<Text> PlayedAgainstEachOther(PlayedEpisodes played)
    {
        int agents = played.Ended.Select(episode => episode.Agent).Distinct().Count(), won = played.CountOf(EpisodeEnding.Success), lost = played.CountOf(EpisodeEnding.Failure);
        if (agents > 1 && won > 0 && won == lost)
            yield return new Text($"In {played.Name}, as many episodes were won as lost. If its agents play against each other, its success rate says nothing about how good it is.", TextTone.Warning);
    }
}
