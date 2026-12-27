using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Which episodes the page offers, by how they ended.</summary>
public enum EndedFilter : byte { AnyWay, Success, Failure, Draw, WithoutResult, Unfinished }

static class EndedFilters
{
    public static IReadOnlyList<RecordedEpisode> Of(this EndedFilter filter, Recording recording) =>
        filter == EndedFilter.AnyWay ? recording.Episodes : [.. recording.Episodes.Where(episode => episode.Ending == EndingOf(filter))];

    static EpisodeEnding EndingOf(EndedFilter filter) => filter switch
    {
        EndedFilter.Success => EpisodeEnding.Success,
        EndedFilter.Failure => EpisodeEnding.Failure,
        EndedFilter.Draw => EpisodeEnding.Draw,
        EndedFilter.Unfinished => EpisodeEnding.Unfinished,
        _ => EpisodeEnding.Ended,
    };
}
