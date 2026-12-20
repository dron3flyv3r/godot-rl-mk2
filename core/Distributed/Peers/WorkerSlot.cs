using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Status;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// One worker id for the whole run, as the learner keeps it: the arguments it is (re)started with, when its process was
/// started (the process itself is in the learner's <see cref="WorkerProcesses"/>), its channel while it has one, its
/// restarts and what its heartbeat last said.
/// </summary>
internal sealed class WorkerSlot
{
    public WorkerSlot(WorkerArgs args, int maxRestarts)
    {
        Args = args;
        MaxRestarts = maxRestarts;
    }

    /// <summary>Set again only before its first start (a resume gives the run fresh worker seeds).</summary>
    public WorkerArgs Args { get; set; }
    public int Id => Args.Worker;
    public int MaxRestarts { get; }
    /// <summary>Set while it is welcomed and connected.</summary>
    public WorkerPeer? Peer { get; set; }
    /// <summary>When its process was started (a timestamp of the learner's clock); null before.</summary>
    public long? StartedAt { get; set; }
    /// <summary>Why the launcher could not start it; read (and cleared) by the next poll.</summary>
    public string? LaunchError { get; set; }
    /// <summary>Set when it was refused for good (protocol, build, token, signature): restarting it would not help.</summary>
    public string? RefusedFor { get; set; }
    public int Restarts { get; set; }
    public WorkerPhase Phase { get; set; } = WorkerPhase.Starting;
    public float StepsPerSecond { get; set; }
    public int Version { get; set; }

    public bool IsGone => Phase is WorkerPhase.GaveUp or WorkerPhase.Stopped;
    public WorkerState State => new(Id, Phase, StepsPerSecond, Version, Restarts, MaxRestarts, Args.Copies);
}
