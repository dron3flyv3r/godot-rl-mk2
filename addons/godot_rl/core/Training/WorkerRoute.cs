using System;
using System.Threading;
using GodotRL.Distributed;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Sync;

namespace GodotRL.Training;

/// <summary>
/// A worker process: its scene collects steps (<see cref="SceneDrive.Collect"/>), its sessions never update, and each
/// session's steps go to the learner through its <see cref="WorkerBehaviorLink"/>. Opening a session waits for the
/// learner's first weights, so the agents' first decision already uses them.
/// <para>In a synchronous run a worker that shipped its round waits here for the next grant of every behavior, and the game
/// does not move meanwhile: every round then starts from the state the last one left, whatever the learner's speed, which is what makes
/// a fixed layout and seed reproducible. The wait keeps polling (heartbeats go on) and ends when the learner answers,
/// stops the run or goes away.</para>
/// <para>When the run is over for the worker (<see cref="ExitCode"/>), its sessions finish, so the launch mode can quit
/// with that code.</para>
/// </summary>
public sealed class WorkerRoute : IUpdateRoute, IProcessExit, IDisposable
{
    static readonly TimeSpan WaitStep = TimeSpan.FromMilliseconds(1);

    public WorkerRoute(WorkerClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (client.Args.Role != ProcessRole.Worker)
            throw new ArgumentException($"A worker's role is Worker, not {client.Args.Role} (a calibration trial runs a CalibrateRoute).", nameof(client));
        Client = client;
    }

    public WorkerClient Client { get; }
    public ProcessRole Role => ProcessRole.Worker;
    public ModuleRouter Messages => Client.Messages;
    public SyncedValues Synced => Client.Synced;
    public SceneDrive Scene => SceneDrive.Collect;
    /// <summary>Set once the run is over for this worker (<see cref="WorkerExitCode"/>).</summary>
    public int? ExitCode => Client.ExitCode;

    /// <summary>A worker never updates: its learner does, so its sessions never start an update here, on any path.</summary>
    public IUpdateRunner CreateUpdateRunner() => new RemoteUpdateRunner();

    public void Open(TrainingSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Client.Link(session);
        WaitForWeights();
    }

    public void Poll(TrainingSession session)
    {
        Client.Poll();
        Client.PollLinks();
        WaitForWeights();
        if (Client.HasOnlyEnded) WaitForExit();
        FinishEnded();
        if (Client.ExitCode is { } code) session.Finish(ReasonFor(code));
    }

    /// <summary>A session that ended on its own steps told the learner; with nothing else left to collect, the learner's stop is waited for here.</summary>
    public void Close(TrainingSession session)
    {
        Client.Unlink(session);
        if (Client.HasOnlyEnded) WaitForExit();
    }

    /// <summary>The handle the learner answered the session's <c>Spec</c> with; null before it did.</summary>
    public BehaviorHandle? HandleOf(TrainingSession session) =>
        Client.Link(session).Handle is { } handle ? new BehaviorHandle(handle) : null;

    /// <summary>The version of the newest weights the session's link loaded (-1 before the first).</summary>
    public int PolicyVersionOf(TrainingSession session) => Client.Link(session).Version;

    public void Dispose() => Client.Dispose();

    /// <summary>
    /// Holds the scene until every behavior that waits has its weights. Once they load (the version boundary), the module messages that came
    /// before them are delivered, so what the learner asked at that boundary (an evaluation) is known before any agent acts.
    /// </summary>
    void WaitForWeights()
    {
        while (Client.NeedsWeights && Client.ExitCode is null)
        {
            Client.Poll();
            if (Client.TryStart()) Client.Messages.Poll();
            else Thread.Sleep(WaitStep);
        }
    }

    /// <summary>Nothing is left to collect here, but only the learner ends a worker: one that left on its own would count as lost.</summary>
    void WaitForExit()
    {
        while (Client.ExitCode is null)
        {
            Client.Poll();
            Thread.Sleep(WaitStep);
        }
    }

    /// <summary>A behavior that ended on the learner ends here too, with its last weights loaded: its agents play on without training.</summary>
    void FinishEnded()
    {
        for (int i = 0; i < Client.Links.Count; i++)
            if (Client.Links[i] is { Ended: { } ended, Session: { IsActive: true } session })
                session.Finish(new FinishReason(ended.Reason == StopReason.Failed ? FinishKind.Failed : FinishKind.Completed, ended.Text, ByType: nameof(WorkerRoute)));
    }

    FinishReason ReasonFor(int code) => code switch
    {
        WorkerExitCode.Stopped => new FinishReason(FinishKind.Completed, Client.ExitReason ?? "", ByType: nameof(WorkerRoute)),
        _ => new FinishReason(FinishKind.Failed, Client.ExitReason ?? "", ByType: nameof(WorkerRoute)),
    };
}
