using GodotRL.Distributed;
using GodotRL.Distributed.Sync;

namespace GodotRL.Training;

/// <summary>
/// One process: <c>session.UpdateIfReady()</c> each tick, inline; module traffic comes back to this process's handlers;
/// synced values take effect every tick (the boundary of one process).
/// </summary>
public sealed class LocalRoute : IUpdateRoute
{
    public ProcessRole Role => ProcessRole.Local;
    public ModuleRouter Messages { get; } = new(ProcessRole.Local);
    public SyncedValues Synced { get; } = new(ProcessRole.Local);
    public SceneDrive Scene => SceneDrive.Collect;
    public IUpdateRunner CreateUpdateRunner() => new InlineUpdateRunner();
    public void Open(TrainingSession session) { }

    public void Poll(TrainingSession session)
    {
        Synced.ApplyPending();
        session.UpdateIfReady();
    }

    public void Close(TrainingSession session) { }
}
