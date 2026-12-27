using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A recording's episodes as buttons, each with how it ended.</summary>
static class EpisodeButtons
{
    /// <param name="option">The tool's option a click sets to the episode's number.</param>
    public static Choices Of(IReadOnlyList<RecordedEpisode> episodes, Expression<System.Func<int>> option) =>
        new Choices([.. episodes.Select(episode => new Choice(episode.Number.ToString(CultureInfo.InvariantCulture), WordOf(episode.Ending), ToneOf(episode.Ending)))])
            .Picks(option, item => episodes[item].Number);

    static string WordOf(EpisodeEnding ending) => ending switch
    {
        EpisodeEnding.Success => "success",
        EpisodeEnding.Failure => "failure",
        EpisodeEnding.Draw => "draw",
        EpisodeEnding.Unfinished => "unfinished",
        _ => "ended",
    };

    static TextTone ToneOf(EpisodeEnding ending) => ending switch
    {
        EpisodeEnding.Success => TextTone.Good,
        EpisodeEnding.Failure => TextTone.Problem,
        _ => TextTone.Normal,
    };
}
