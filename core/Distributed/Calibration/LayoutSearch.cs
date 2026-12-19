using System;
using System.Collections.Generic;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The layout search, as a state machine without time or processes: <see cref="Next"/> says which layout to measure,
/// <see cref="Report"/> takes its measurement. It starts at one worker with one copy and goes through four phases:
/// <list type="number">
/// <item><b>Workers</b>: doubles the workers (up to the cores minus one) while the speed rises by at least
/// <see cref="CalibrationSettings.MinGain"/>.</item>
/// <item><b>Copies</b>: doubles the copies per worker the same way.</item>
/// <item><b>Trade</b>: once neither helps any more (or the update budget blocks more agents), trades workers for copies
/// at the same agents (<c>W/2 × 2C</c>, then <c>W/4 × 4C</c> …) while that is at least as fast, since copies are cheaper
/// than processes.</item>
/// <item><b>Cap</b>: the first layout the budget blocked (<see cref="CalibrationBudget.Allows"/>: its agents × the step
/// floor would raise the update past Steps per update) is measured once, so the outcome can say how much faster it would
/// have been. Skipped once a trade was kept: trading already found more speed within the budget, so the blocked layout
/// is unlikely to be worth a larger update, and the trial is the slowest of the search.</item>
/// </list>
/// The outcome is the fastest layout measured. A number the node fixed (<see cref="CalibrationSettings.FixedWorkers"/>,
/// <see cref="CalibrationSettings.FixedCopies"/>) is held in every trial and not searched, so fixed workers search only
/// the copies, and neither trades. Each trial with more than one copy carries its isolation verdict
/// (<see cref="IsolationJudge"/>): copies that leak end the copies and trade phases and are never chosen; an inconclusive
/// verdict does not. A trial that fails is recorded with its reason (<see cref="CalibrationTrial.Failure"/>) and ends its
/// phase; only a failed baseline fails the calibration.
/// </summary>
public sealed class LayoutSearch
{
    enum Phase { Baseline, Workers, Copies, Trade, Cap, Done }

    readonly CalibrationSettings _settings;
    readonly List<CalibrationTrial> _trials = new();
    Phase _phase = Phase.Baseline;
    WorkerLayout _best;
    float _bestSpeed;
    IsolationVerdict _bestIsolation = IsolationVerdict.Unchecked;
    float _baselineSpeed;
    int _agentsPerCopy;
    IsolationVerdict? _leak;
    WorkerLayout? _blocked;
    bool _tradeKept;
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
    /// <summary>Every trial so far, failed ones included, in the order they ran.</summary>
    public IReadOnlyList<CalibrationTrial> Trials => _trials;

    /// <summary>The most trials the search can still need from here (an upper bound; it ends early when the speed stops rising).</summary>
    public int TrialsAtMost => IsDone ? _trials.Count : _trials.Count + Math.Max(1, WorkerSteps() + CopySteps() + TradeSteps() + CapSteps());

    public void Report(TrialResult result)
    {
        if (_next is not { } expected) throw new InvalidOperationException("The search is done; nothing is waiting for a measurement.");
        if (result.Layout != expected) throw new ArgumentException($"The search is waiting for {expected}, not {result.Layout}.", nameof(result));
        switch (_phase)
        {
            case Phase.Baseline: AfterBaseline(result); break;
            case Phase.Workers or Phase.Copies: AfterCandidate(result, _settings.MinGain); break;
            case Phase.Trade: AfterCandidate(result, 0f); break;
            case Phase.Cap: AfterCap(result); break;
        }
    }

    /// <summary>The decision; valid once <see cref="IsDone"/>.</summary>
    public CalibrationOutcome Outcome(DateTimeOffset at)
    {
        if (!IsDone) throw new InvalidOperationException("The search is not done.");
        if (_failure is not null) return new CalibrationOutcome(_settings.First, 1f, 0, _trials, null, 0f, IsolationVerdict.Unchecked, at, _failure);
        float speedup = _baselineSpeed > 0f ? _bestSpeed / _baselineSpeed : 1f;
        bool capped = _blocked is not null && _uncappedSpeedup > speedup;
        var isolation = _leak ?? (_best.CopiesPerWorker > 1 ? _bestIsolation : IsolationVerdict.Unchecked);
        return new CalibrationOutcome(_best, speedup, _agentsPerCopy, _trials, capped ? _best.Workers : null, capped ? _uncappedSpeedup : 0f, isolation, at)
        {
            NextWorkers = capped ? _blocked!.Value.Workers : null,
        };
    }

    void AfterBaseline(TrialResult result)
    {
        if (result.Failed || result.StepsPerSecond <= 0f)
        {
            _failure = result.Failure ?? "one process took no steps";
            _trials.Add(new CalibrationTrial(result.Layout, 0f, 0f, _failure));
            Finish();
            return;
        }
        _agentsPerCopy = Math.Max(1, result.AgentsPerCopy);
        _baselineSpeed = _bestSpeed = result.StepsPerSecond;
        _bestIsolation = result.Isolation;
        Record(result);
        _phase = Phase.Workers;
        Advance();
    }

    /// <summary>A growing or trading trial: kept when it is at least <paramref name="gain"/> faster, else its phase ends.</summary>
    void AfterCandidate(TrialResult result, float gain)
    {
        Record(result);
        if (result.IsolationLeak) _leak ??= result.Isolation;
        bool kept = !result.Failed && !result.IsolationLeak && result.StepsPerSecond >= _bestSpeed * (1f + gain);
        if (kept)
        {
            _best = result.Layout;
            _bestSpeed = result.StepsPerSecond;
            _bestIsolation = result.Isolation;
            _tradeKept |= _phase == Phase.Trade;
        }
        else _phase++;
        Advance();
    }

    void AfterCap(TrialResult result)
    {
        Record(result);
        if (result.IsolationLeak) _leak ??= result.Isolation;
        else if (!result.Failed) _uncappedSpeedup = _baselineSpeed > 0f ? result.StepsPerSecond / _baselineSpeed : 0f;
        Finish();
    }

    void Record(TrialResult result) => _trials.Add(result.Failed
        ? new CalibrationTrial(result.Layout, 0f, 0f, result.Failure)
        : new CalibrationTrial(result.Layout, result.StepsPerSecond, _baselineSpeed > 0f ? result.StepsPerSecond / _baselineSpeed : 1f));

    /// <summary>Picks the next layout from the current phase, moving on when a phase has nothing (allowed) left.</summary>
    void Advance()
    {
        while (_phase != Phase.Done)
        {
            if (Candidate() is not { } candidate)
            {
                _phase++;
                continue;
            }
            if (_phase != Phase.Cap && !_settings.Budget.Allows(candidate, _agentsPerCopy))
            {
                if (_phase != Phase.Trade) _blocked ??= candidate;
                _phase++;
                continue;
            }
            _next = candidate;
            return;
        }
        Finish();
    }

    WorkerLayout? Candidate() => _phase switch
    {
        Phase.Workers => _best.Workers < _settings.MaxWorkers ? new WorkerLayout(Math.Min(_best.Workers * 2, _settings.MaxWorkers), _best.CopiesPerWorker) : null,
        Phase.Copies => SearchesCopies ? new WorkerLayout(_best.Workers, Math.Min(_best.CopiesPerWorker * 2, _settings.MaxCopiesPerWorker)) : null,
        Phase.Trade => Trades ? new WorkerLayout(_best.Workers / 2, Math.Min(_best.CopiesPerWorker * 2, _settings.MaxCopiesPerWorker)) : null,
        Phase.Cap => _tradeKept ? null : _blocked,
        _ => null,
    };

    bool SearchesCopies => _leak is null && _settings.FixedCopies is null && _best.CopiesPerWorker < _settings.MaxCopiesPerWorker;

    bool Trades => SearchesCopies && _settings.FixedWorkers is null && _best.Workers > 1;

    void Finish()
    {
        _phase = Phase.Done;
        _next = null;
    }

    int WorkerSteps() => _phase <= Phase.Workers ? CountDoublings(_best.Workers, _settings.MaxWorkers) : 0;

    int CopySteps() => _phase <= Phase.Copies && SearchesCopies ? CountDoublings(_best.CopiesPerWorker, _settings.MaxCopiesPerWorker) : 0;

    int TradeSteps()
    {
        if (_phase > Phase.Trade || _leak is not null || _settings.FixedWorkers is not null || _settings.FixedCopies is not null) return 0;
        int workers = _phase <= Phase.Workers ? _settings.MaxWorkers : _best.Workers;
        int copies = _phase <= Phase.Copies ? _settings.First.CopiesPerWorker : _best.CopiesPerWorker;
        return Math.Min(CountDoublings(1, workers), CountDoublings(copies, _settings.MaxCopiesPerWorker));
    }

    int CapSteps() => _tradeKept ? 0 : _phase <= Phase.Copies || _phase <= Phase.Cap && _blocked is not null ? 1 : 0;

    static int CountDoublings(int from, int to)
    {
        int count = 0;
        for (int at = from; at < to; at *= 2) count++;
        return count;
    }
}
