using GodotRL.Distributed;
using GodotRL.Distributed.Sync;

namespace GodotRL.Training;

/// <summary>
/// What a host does with a session's steps each tick: train here (<see cref="LocalRoute"/>), ship them to a learner
/// and load the policies it sends back (a worker), or take workers' steps and train on them (a learner). The
/// Academy asks its modules for one route per run (one answer, scene scope) and calls it for every session; the
/// distributed feature adds its routes as new files.
/// </summary>
[Exclusive("route the steps of each session", ExclusiveScope.Scene)]
public interface IUpdateRoute
{
    ProcessRole Role { get; }
    /// <summary>Module traffic across processes; goes into every session's <c>SessionOptions.Messages</c>.</summary>
    ModuleRouter Messages { get; }
    /// <summary>Values decided where training happens, read where the scene runs; modules reach it as <c>RunSetup.Synced</c>.</summary>
    SyncedValues Synced { get; }
    /// <summary>What this process's scene does: collect steps, preview the newest weights, or nothing.</summary>
    SceneDrive Scene { get; }
    /// <summary>
    /// A new runner for one session's updates (<c>SessionOptions.UpdateRunner</c>): the route's say on whether and where the
    /// session updates. A route whose process never updates (a worker) returns a <see cref="RemoteUpdateRunner"/>.
    /// </summary>
    IUpdateRunner CreateUpdateRunner();
    /// <summary>A session was built (a learner attaches its channels for that behavior).</summary>
    void Open(TrainingSession session);
    /// <summary>Once per physics tick per active session, after every agent ticked.</summary>
    void Poll(TrainingSession session);
    /// <summary>The session ended.</summary>
    void Close(TrainingSession session);
    /// <summary>
    /// The whole run is ending (stopped or failed), before its sessions wait for a running update and finish: a learner
    /// stops its workers now, so a long update does not leave them without heartbeats.
    /// </summary>
    void Finishing(FinishReason reason) { }
    /// <summary>
    /// How this run's processes name the session's behavior in module messages (an evaluation's requests and reports);
    /// null while not known (a worker before the learner accepted its <c>Spec</c>), or on a route that does not
    /// address behaviors.
    /// </summary>
    BehaviorHandle? HandleOf(TrainingSession session) => null;
    /// <summary>The policy version the session's agents act with in this process: a worker's newest loaded weights.</summary>
    int PolicyVersionOf(TrainingSession session) => session.Trainer?.UpdateCount ?? -1;
}
