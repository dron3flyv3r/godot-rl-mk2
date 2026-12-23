using System.Collections.Generic;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;

namespace GodotRL.Training;

/// <summary>
/// One process: <c>session.UpdateIfReady()</c> each tick, inline; module traffic comes back to this process's handlers;
/// synced values take effect every tick (the boundary of one process), and once more when a session ends, so a value
/// published by its last update still reaches the watchers. Sessions are numbered in the order they open
/// (<see cref="HandleOf"/>), so module messages name a behavior as they do between processes.
/// </summary>
public sealed class LocalRoute : IUpdateRoute
{
    readonly Dictionary<TrainingSession, BehaviorHandle> _handles = new();

    public ProcessRole Role => ProcessRole.Local;
    public ModuleRouter Messages { get; } = new(ProcessRole.Local);
    public SyncedValues Synced { get; } = new(ProcessRole.Local);
    public SceneDrive Scene => SceneDrive.Collect;
    public IUpdateRunner CreateUpdateRunner() => new InlineUpdateRunner();
    public void Open(TrainingSession session)
    {
        if (!_handles.ContainsKey(session)) _handles[session] = new BehaviorHandle(checked((ushort)(_handles.Count + 1)));
    }

    public void Poll(TrainingSession session)
    {
        Messages.PassRound();
        Synced.ApplyPending();
        session.UpdateIfReady();
    }

    public void Close(TrainingSession session) => Synced.ApplyPending();

    public BehaviorHandle? HandleOf(TrainingSession session) => _handles.TryGetValue(session, out var handle) ? handle : null;
}
