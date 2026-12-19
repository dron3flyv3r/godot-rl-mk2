using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Threading;
using GodotRL.Distributed.Launch;

namespace GodotRL.Distributed.Peers;

/// <summary>
/// The worker processes a host started through its launcher, by worker id: starting one, reading what it prints (each line
/// to the host's output once, and the last few kept to explain a failure), and ending them: a grace for them to exit on
/// their own after the host told them to stop, then a kill. The learner and a calibration trial's host both keep theirs
/// here; what to do about a process that ended (start it again, fail the trial) stays with them.
/// </summary>
internal sealed class WorkerProcesses : IDisposable
{
    static readonly TimeSpan WaitStep = TimeSpan.FromMilliseconds(20);

    readonly IWorkerLauncher? _launcher;
    readonly Action<int, string> _output;
    readonly TimeProvider _clock;
    readonly int _keptLines;
    readonly Dictionary<int, IWorkerProcess> _running = new();
    readonly Queue<string> _recent = new();
    long? _stoppingSince;

    /// <param name="launcher">Starts the processes; null when they are started some other way (they join by themselves).</param>
    /// <param name="output">Where each printed line goes, with its worker id.</param>
    /// <param name="keptLines">How many of the newest lines (over every process) <see cref="RecentOutput"/> keeps.</param>
    public WorkerProcesses(IWorkerLauncher? launcher, Action<int, string> output, TimeProvider clock, int keptLines = 0)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfNegative(keptLines);
        _launcher = launcher;
        _output = output;
        _clock = clock;
        _keptLines = keptLines;
    }

    /// <summary>Whether a launcher starts the processes (else there are none to watch).</summary>
    public bool Launches => _launcher is not null;

    /// <summary>Whether a process of the host's still runs.</summary>
    public bool AnyRunning
    {
        get
        {
            foreach (var process in _running.Values)
                if (process.IsRunning) return true;
            return false;
        }
    }

    /// <summary>The process of <paramref name="worker"/> while the host has one; null before it started and after it ended.</summary>
    public IWorkerProcess? Of(int worker) => _running.GetValueOrDefault(worker);

    /// <summary>Starts the process <paramref name="args"/> names (ending the one it had first); throws what the launcher throws.</summary>
    public void Launch(WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (_launcher is null) return;
        End(args.Worker);
        _running[args.Worker] = _launcher.Launch(args);
    }

    /// <summary><see cref="Launch"/>; false with the launcher's reason when it could not start the process.</summary>
    public bool TryLaunch(WorkerArgs args, [NotNullWhen(false)] out string? error)
    {
        try
        {
            Launch(args);
            error = null;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            error = e.Message;
            return false;
        }
    }

    /// <summary>Every line each process printed since the last call, to the output.</summary>
    public void Forward()
    {
        foreach (var (worker, process) in _running) Forward(worker, process);
    }

    /// <summary>The newest lines the processes printed, as " (last output: … | …)"; empty when none.</summary>
    public string RecentOutput()
    {
        if (_recent.Count == 0) return "";
        var text = new StringBuilder(" (last output: ");
        text.AppendJoin(" | ", _recent).Append(')');
        return text.ToString();
    }

    /// <summary>The process of <paramref name="worker"/> ends now: what it printed last is read, then it is killed if it still runs.</summary>
    public void End(int worker)
    {
        if (!_running.Remove(worker, out var process)) return;
        Forward(worker, process);
        if (process.IsRunning) process.Kill();
        process.Dispose();
    }

    /// <summary>
    /// After the host told its workers to stop: true once every process exited or <paramref name="grace"/> passed since
    /// the first call (then the ones still running are killed). Never blocks; their output is read meanwhile.
    /// </summary>
    public bool Settled(TimeSpan grace)
    {
        Forward();
        _stoppingSince ??= _clock.GetTimestamp();
        if (AnyRunning && _clock.GetElapsedTime(_stoppingSince.Value) <= grace) return false;
        EndAll();
        return true;
    }

    /// <summary><see cref="Settled"/>, waited for: blocks up to <paramref name="grace"/> (a host that is being disposed).</summary>
    public void WaitUntilSettled(TimeSpan grace)
    {
        while (!Settled(grace)) Thread.Sleep(WaitStep);
    }

    /// <summary>Ends every process at once.</summary>
    public void Dispose() => EndAll();

    void EndAll()
    {
        foreach (var (worker, process) in _running)
        {
            Forward(worker, process);
            if (process.IsRunning) process.Kill();
            process.Dispose();
        }
        _running.Clear();
    }

    void Forward(int worker, IWorkerProcess process)
    {
        while (process.TryReadLine(out string line))
        {
            _output(worker, line);
            if (_keptLines == 0) continue;
            if (_recent.Count == _keptLines) _recent.Dequeue();
            _recent.Enqueue($"worker {worker}: {line}");
        }
    }
}
