using System;
using System.Collections.Generic;
using GodotRL.Academy;
using GodotRL.Bridge;
using GodotRL.Data;
using GodotRL.Distributed;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Sync;
using GodotRL.Training;

namespace GodotRL.MultiProcess.Calibration;

/// <summary>
/// The route of a calibration trial process (<see cref="ProcessRole.Calibrate"/>, started by the learner through a
/// launcher): the scene runs and its agents act with the real policy, but nothing trains. First its isolation probe
/// (<see cref="CopyProbe"/>, one <see cref="ProbeSink"/> around each session's sink) plays scripted actions for a few ticks
/// and records copy 0; the trial measures only after it. A trial whose terms ask for no probe ticks
/// (<see cref="CalibrationSettings.IsolationTicks"/> 0) runs none and measures from the welcome. Each tick it cuts the
/// sessions' steps out the way a worker does (<see cref="ITrainer.TakeSteps"/>) and drops them, counts them, and hands
/// the count and the sessions' active agents (<see cref="ActiveAgents"/>) to its <see cref="TrialWorker"/>, which
/// measures, reports and ends the trial. When the trial ends, the sessions finish and <see cref="ExitCode"/> says how the
/// process should exit. <c>RLMultiProcess</c> answers <c>CreateRoute</c> with it when the process was launched with
/// <see cref="ProcessRole.Calibrate"/> worker arguments.
/// </summary>
public sealed class CalibrateRoute(TrialWorker worker) : IUpdateRoute, IProcessExit, IAgentSinkWrapper, IDisposable
{
    readonly CopyProbe? _probe = worker.Settings.IsolationTicks > 0 ? new(worker.Settings) : null;
    readonly List<TrainingSession> _sessions = new();
    long _steps;
    bool _ended;

    public ProcessRole Role => ProcessRole.Calibrate;
    public ModuleRouter Messages { get; } = new(ProcessRole.Calibrate);
    public SyncedValues Synced { get; } = new(ProcessRole.Worker);
    public SceneDrive Scene => SceneDrive.Collect;

    /// <summary>The code this process exits with once the trial is over (<see cref="WorkerExitCode"/>); null while it goes on.</summary>
    public int? ExitCode => worker.ExitCode;

    /// <summary>A trial never updates: its sessions never start an update here.</summary>
    public IUpdateRunner CreateUpdateRunner() => new RemoteUpdateRunner();

    public void Open(TrainingSession session) => _sessions.Add(session);

    public void Poll(TrainingSession session)
    {
        if (_ended || session.Trainer is not { } trainer) return;
        _steps += trainer.TakeSteps().Count;
        if (session != _sessions[0]) return;
        worker.Poll(_steps, TotalAgents(), _probe);
        if (worker.ExitCode is { } code) End(code);
    }

    IAgentSink IAgentSinkWrapper.Wrap(TrainingSession session, IAgentSink sink, AgentStepper stepper) =>
        _probe is { } probe ? new ProbeSink(sink, probe, session, stepper) : sink;

    public void Close(TrainingSession session) => _sessions.Remove(session);

    public void Dispose() => worker.Dispose();

    int TotalAgents()
    {
        int total = 0;
        foreach (var session in _sessions) total += session.Trainer?.Get<ActiveAgents>()?.Count ?? 0;
        return total;
    }

    void End(int code)
    {
        _ended = true;
        var reason = code == WorkerExitCode.Stopped
            ? new FinishReason(FinishKind.Completed, "the calibration trial is over", nameof(CalibrateRoute))
            : new FinishReason(FinishKind.Failed, worker.Failure, nameof(CalibrateRoute));
        foreach (var session in _sessions.ToArray()) session.Finish(reason);
    }
}
