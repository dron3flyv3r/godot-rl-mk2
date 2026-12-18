using System;
using System.Collections.Generic;
using GodotRL.Academy;
using GodotRL.Bridge;
using GodotRL.Keys;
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
/// and records copy 0; the trial measures only after it. Each tick it cuts the sessions'
/// steps out the way a worker does (<see cref="ITrainer.TakeSteps"/>) and drops them, counts them and the agents, and hands
/// the counts to its <see cref="TrialWorker"/>, which measures, reports and ends the trial. When the trial ends, the sessions
/// finish and <see cref="ExitCode"/> says how the process should exit. <c>RLMultiProcess</c> answers
/// <c>CreateRoute</c> with it when the process was launched with <see cref="ProcessRole.Calibrate"/> worker arguments.
/// </summary>
public sealed class CalibrateRoute(TrialWorker worker) : IUpdateRoute, IAgentSinkWrapper
{
    readonly CopyProbe _probe = new(worker.Settings);
    readonly List<TrainingSession> _sessions = new();
    readonly Dictionary<TrainingSession, HashSet<int>> _agents = new();
    long _steps;
    bool _ended;

    public ProcessRole Role => ProcessRole.Calibrate;
    public ModuleRouter Messages { get; } = new(ProcessRole.Calibrate);
    public SyncedValues Synced { get; } = new(ProcessRole.Worker);
    public SceneDrive Scene => SceneDrive.Collect;

    /// <summary>The code this process exits with once the trial is over (<see cref="WorkerExitCode"/>); null while it goes on.</summary>
    public int? ExitCode => worker.ExitCode;

    public IUpdateRunner CreateUpdateRunner() => new InlineUpdateRunner();

    public void Open(TrainingSession session)
    {
        _sessions.Add(session);
        _agents[session] = new HashSet<int>();
    }

    public void Poll(TrainingSession session)
    {
        if (_ended || session.Trainer is not { } trainer) return;
        Discard(session, trainer);
        if (session != _sessions[0]) return;
        worker.Poll(_steps, TotalAgents(), _probe);
        if (worker.ExitCode is { } code) End(code);
    }

    IAgentSink IAgentSinkWrapper.Wrap(TrainingSession session, IAgentSink sink, AgentStepper stepper) =>
        new ProbeSink(sink, _probe, session, stepper);

    public void Close(TrainingSession session)
    {
        _sessions.Remove(session);
        _agents.Remove(session);
    }

    void Discard(TrainingSession session, ITrainer trainer)
    {
        var taken = trainer.TakeSteps();
        int rows = taken.Count;
        if (rows == 0) return;
        _steps += rows;
        var seen = _agents[session];
        var ids = taken.Column(Std.Columns.Agent);
        for (int row = 0; row < rows; row++) seen.Add(ids[row]);
    }

    int TotalAgents()
    {
        int total = 0;
        foreach (var seen in _agents.Values) total += seen.Count;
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
