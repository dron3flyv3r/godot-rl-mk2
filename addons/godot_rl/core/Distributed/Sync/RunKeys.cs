using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Sync;

/// <summary>The synced values the learner itself publishes for every worker.</summary>
public static class RunKeys
{
    /// <summary>How the run spreads; a worker sizes its fragments by it (its share of an update).</summary>
    public static readonly SyncedKey<WorkerLayout> Layout = new("multiprocess/layout", WorkerLayoutCodec.Instance);
}
