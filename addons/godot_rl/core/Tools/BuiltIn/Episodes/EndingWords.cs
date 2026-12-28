namespace GodotRL.Tools.BuiltIn;

/// <summary>How the end of an episode reads, and its colour.</summary>
static class EndingWords
{
    public static string Word(this EpisodeEnding ending) => ending switch
    {
        EpisodeEnding.Success => "success",
        EpisodeEnding.Failure => "failure",
        EpisodeEnding.Draw => "draw",
        EpisodeEnding.Unfinished => "unfinished",
        _ => "ended",
    };

    public static TextTone Tone(this EpisodeEnding ending) => ending switch
    {
        EpisodeEnding.Success => TextTone.Good,
        EpisodeEnding.Failure => TextTone.Problem,
        _ => TextTone.Normal,
    };
}
