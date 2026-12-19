using System;
using System.Collections.Generic;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The layout search, as a state machine without time or processes: <see cref="Next"/> says which layout to measure,
/// <see cref="Report"/> takes its measurement. It starts at one worker with one copy, doubles the workers (up to the
/// cores minus one) while the speed rises by at least <see cref="CalibrationSettings.MinGain"/>, then doubles the copies
/// per worker the same way. A number the node fixed (<see cref="CalibrationSettings.FixedWorkers"/>,
/// <see cref="CalibrationSettings.FixedCopies"/>) is held in every trial and not searched. Each trial with more than one
/// copy carries its isolation verdict (<see cref="IsolationJudge"/>): copies that leak end the copies search and keep one
/// copy per worker; an inconclusive verdict does not. A layout whose agents × the step floor would raise the update past
/// Steps per update is not chosen (<see cref="CalibrationBudget.Allows"/>); the first such layout is measured once, so the
/// outcome can say how much faster it would have been.
/// </summary>
public sealed class LayoutSearch
{
    enum Phase { Baseline, Workers, Copies, Probe, Done }

    readonly CalibrationSettings _settings;
    readonly List<CalibrationTrial> _trials = new();
    Phase _phase = Phase.Baseline;
    WorkerLayout _best;
    float _bestSpeed;
    float _baselineSpeed;
    int _agentsPerCopy;
    IsolationVerdict _isolation = IsolationVerdict.Unchecked;
    WorkerLayout? _blocked;
    WorkerLayout? _next;
    float _uncappedSpeedup;
    string? _failure;

    public LayoutSearch(CalibrationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _best = settings.First;
        _next = settings.First;
    }

    public bool IsDone => _phase == Phase.Done;
    /// <summary>The layout to measure now; null once the search is done.</summary>
    public WorkerLayout? Next => _next;
    public IReadOnlyList<CalibrationTrial> Trials => _trials;

    /// <summary>The most trials the search can still need from here (an upper bound; it ends early when the speed stops rising).</summary>
    public int TrialsAtMost => _trials.Count + (IsDone ? 0 : 1 + RemainingWorkerDoublings() + RemainingCopyDoublings() + (_blocked is null ? 1 : 0));

    public void Report(TrialResult result)
    {
        if (_next is not { } expected) throw new InvalidOperationException("The search is done; nothing is waiting for a measurement.");
        if (result.Layout != expected) throw new ArgumentException($"The search is waiting for {expected}, not {result.Layout}.", nameof(result));
        switch (_phase)
        {
            case Phase.Baseline: AfterBaseline(result); break;
            case Phase.Workers: AfterCandidate(result, Phase.Copies); break;
            case Phase.Copies: AfterCandidate(result, Phase.Probe); break;
            case Phase.Probe: AfterProbe(result); break;
        }
    }

    /// <summary>The decision; valid once <see cref="IsDone"/>.</summary>
    public CalibrationOutcome Outcome(DateTimeOffset at)
    {
        if (!IsDone) throw new InvalidOperationException("The search is not done.");
        if (_failure is not null) return new CalibrationOutcome(_settings.First, 1f, 0, _trials, null, 0f, IsolationVerdict.Unchecked, at, _failure);
        float speedup = _baselineSpeed > 0f ? _bestSpeed / _baselineSpeed : 1f;
        bool capped = _blocked is not null && _uncappedSpeedup > speedup;
        return new CalibrationOutcome(_best, speedup, _agentsPerCopy, _trials, capped ? _best.Workers : null, capped ? _uncappedSpeedup : 0f, _isolation, at)
        {
            NextWorkers = capped ? _blocked!.Value.Workers : null,
        };
    }

    void AfterBaseline(TrialResult result)
    {
        if (result.Failed || result.StepsPerSecond <= 0f)
        {
            _failure = result.Failure ?? "one process took no steps";
            Finish();
            return;
        }
        _agentsPerCopy = Math.Max(1, result.AgentsPerCopy);
        _baselineSpeed = _bestSpeed = result.StepsPerSecond;
        Record(result);
        _phase = Phase.Workers;
        Advance();
    }

    void AfterCandidate(TrialResult result, Phase afterwards)
    {
        if (result.Failed)
        {
            _phase = afterwards;
            Advance();
            return;
        }
        Record(result);
        if (result.Layout.CopiesPerWorker > 1 && !_isolation.Leaks) _isolation = result.Isolation;
        bool faster = !result.IsolationLeak && result.StepsPerSecond >= _bestSpeed * (1f + _settings.MinGain);
        if (faster)
        {
            _best = result.Layout;
            _bestSpeed = result.StepsPerSecond;
        }
        else _phase = afterwards;
        Advance();
    }

    void AfterProbe(TrialResult result)
    {
        if (!result.Failed)
        {
            Record(result);
            _uncappedSpeedup = _baselineSpeed > 0f ? result.StepsPerSecond / _baselineSpeed : 0f;
        }
        Finish();
    }

    void Record(TrialResult result) =>
        _trials.Add(new CalibrationTrial(result.Layout, result.StepsPerSecond, _baselineSpeed > 0f ? result.StepsPerSecond / _baselineSpeed : 1f));

    /// <summary>Picks the next layout from the current phase, moving on when a phase has nothing left.</summary>
    void Advance()
    {
        while (true)
        {
            var candidate = Candidate();
            if (candidate is null)
            {
                if (_phase == Phase.Workers) _phase = Phase.Copies;
                else if (_phase == Phase.Copies) _phase = Phase.Probe;
                else
                {
                    Finish();
                    return;
                }
                continue;
            }
            if (_phase != Phase.Probe && !_settings.Budget.Allows(candidate.Value, _agentsPerCopy))
            {
                _blocked ??= candidate;
                _phase = _phase == Phase.Workers ? Phase.Copies : Phase.Probe;
                continue;
            }
            _next = candidate;
            return;
        }
    }

    WorkerLayout? Candidate() => _phase switch
    {
        Phase.Workers => _best.Workers < _settings.MaxWorkers ? new WorkerLayout(Math.Min(_best.Workers * 2, _settings.MaxWorkers), _best.CopiesPerWorker) : null,
        Phase.Copies => !_isolation.Leaks && _settings.FixedCopies is null && _best.CopiesPerWorker < _settings.MaxCopiesPerWorker
            ? new WorkerLayout(_best.Workers, Math.Min(_best.CopiesPerWorker * 2, _settings.MaxCopiesPerWorker))
            : null,
        Phase.Probe => _blocked,
        _ => null,
    };

    void Finish()
    {
        _phase = Phase.Done;
        _next = null;
    }

    int RemainingWorkerDoublings() => _phase <= Phase.Workers ? CountDoublings(_best.Workers, _settings.MaxWorkers) : 0;
    int RemainingCopyDoublings() => _phase <= Phase.Copies && !_isolation.Leaks && _settings.FixedCopies is null ? CountDoublings(_best.CopiesPerWorker, _settings.MaxCopiesPerWorker) : 0;

    static int CountDoublings(int from, int to)
    {
        int count = 0;
        for (int at = from; at < to; at *= 2) count++;
        return count;
    }
}
