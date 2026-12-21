using GodotRL.Distributed.Sync;
using GodotRL.Fields;

namespace GodotRL.Curriculum;

/// <summary>The synced keys of the built-in curriculum (<c>RLCurriculumLearning</c>, one per scene).</summary>
public static class CurriculumKeys
{
    /// <summary>
    /// The table episodes draw from, as decided where training happens. Its values are read with the run's parameter
    /// <paramref name="fields"/>, so the key is made per run; keys compare by name, so every one made here is the same key.
    /// </summary>
    public static SyncedKey<ParamTable> Table(FieldSchema fields) => new("curriculum/table", new ParamTableCodec(fields));
}
