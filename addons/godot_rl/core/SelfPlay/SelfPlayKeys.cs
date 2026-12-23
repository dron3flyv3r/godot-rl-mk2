using GodotRL.Distributed;
using GodotRL.Distributed.Sync;

namespace GodotRL.SelfPlay;

/// <summary>
/// What self-play sends between processes. A saved line-up has a key of its own per slot, so each is sent once, and arrives at
/// the same boundary as the odds that name it.
/// </summary>
public static class SelfPlayKeys
{
    /// <summary>Finished matches, from where they are played to where training happens.</summary>
    public static readonly ModuleChannel Results = new("self_play/results");

    public static SyncedKey<OpponentOdds> Odds(int lineUp) => new($"self_play/line_up_{lineUp}/odds", OpponentOdds.Codec);
    public static SyncedKey<SavedLineUp> Slot(int lineUp, int slot) => new($"self_play/line_up_{lineUp}/slot_{slot}", SavedLineUp.Codec);
}
