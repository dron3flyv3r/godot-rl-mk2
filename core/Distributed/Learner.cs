using System;
using System.Collections.Generic;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Status;
using GodotRL.Distributed.Sync;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The learner side of a multi-process run: listens for workers, checks each one's <c>Hello</c> and each behavior's
/// <c>Spec</c>, takes their fragments by its sync strategy, updates, and sends weights and synced values back. Never
/// blocks: <see cref="Poll"/> once per tick does all of it. Usable without a scene (over a <c>LoopbackTransport</c>).
/// </summary>
public sealed class Learner : IDisposable
{
    public Learner(ITransport transport, LearnerOptions options)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(options);
        Options = options;
        Messages = new ModuleRouter(ProcessRole.Learner);
        Synced = new SyncedValues(ProcessRole.Learner);
        throw new NotImplementedException("Learner: step 5, part P2.");
    }

    public LearnerOptions Options { get; }
    /// <summary>Where workers connect (the listener's endpoint, with a free port filled in).</summary>
    public string Endpoint => throw new NotImplementedException();
    public LearnerStatus Status { get; } = new();
    public IReadOnlyList<WorkerState> Workers => Status.Workers;
    public SyncedValues Synced { get; }
    public ModuleRouter Messages { get; }

    /// <summary>The learner side of <paramref name="session"/>'s behavior; made on first use.</summary>
    public ILearnerBehaviorHost Host(TrainingSession session) => throw new NotImplementedException();

    /// <summary>Accepts workers, reads their messages, updates when the strategy says so, sends weights. Once per tick.</summary>
    public void Poll() => throw new NotImplementedException();

    /// <summary>Sends <c>Stop</c> to every worker and closes their channels.</summary>
    public void Stop(StopReason reason, string text) => throw new NotImplementedException();

    public void Dispose() { }
}
