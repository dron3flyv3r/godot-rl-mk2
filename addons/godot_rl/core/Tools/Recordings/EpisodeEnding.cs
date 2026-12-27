namespace GodotRL.Tools;

/// <summary>How a recorded episode ended: the game's result, <see cref="Ended"/> when nobody gave one, or <see cref="Unfinished"/> when the recording stopped first.</summary>
public enum EpisodeEnding : byte { Ended, Success, Failure, Draw, Unfinished }
