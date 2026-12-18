using System;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Sync;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The worker side of a multi-process run: connects to the learner, says <c>Hello</c>, applies <c>Welcome</c> and
/// synced values at version boundaries, links each behavior (<see cref="Link"/>), sends heartbeats and exits when told to
/// stop or when the learner goes away. Never blocks: <see cref="Poll"/> once per tick.
/// </summary>
public sealed class WorkerClient : IDisposable
{
    public WorkerClient(ITransport transport, WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(args);
        Args = args;
        Synced = new SyncedValues(ProcessRole.Worker);
        throw new NotImplementedException("WorkerClient: step 5, part P2.");
    }

    public WorkerArgs Args { get; }
    public SyncedValues Synced { get; }
    public ModuleRouter Messages => throw new NotImplementedException();
    /// <summary>Set when the run is over for this worker: the code it exits with (<see cref="WorkerExitCode"/>).</summary>
    public int? ExitCode { get; }

    public WorkerBehaviorLink Link(TrainingSession session) => throw new NotImplementedException();

    public void Poll() => throw new NotImplementedException();

    public void Dispose() { }
}
