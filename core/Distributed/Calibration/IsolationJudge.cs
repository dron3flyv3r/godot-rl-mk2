using System;
using GodotRL.Distributed.Layout;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// Gives each trial of one calibration its isolation verdict, from the copy trace of its <see cref="TracedWorker"/>, and
/// says which trials run the probe at all (<see cref="Probes"/>), so a calibration spends probe time only where a verdict
/// can come of it. The first trial with one copy per worker (the 1 × 1 baseline) gives the reference trace. The next trial
/// with one copy is the control: its worker runs the same copy with the same seed, so a trace that differs means the game
/// does not replay the same from its seed, and every later verdict is <see cref="IsolationState.Inconclusive"/> instead of
/// a false leak. A trial with more copies is judged against the reference (<see cref="CopyIsolation.Judge"/>). Without
/// a copies search (<see cref="CalibrationSettings.ChecksIsolation"/>) nothing is probed and every verdict is
/// <see cref="IsolationState.Unchecked"/>.
/// </summary>
public sealed class IsolationJudge(CalibrationSettings settings)
{
    /// <summary>The worker whose trace a trial reports (the same id, so the same seed, in every trial).</summary>
    public const int TracedWorker = 1;

    readonly CalibrationSettings _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    CopyTrace? _alone;
    bool _controlled;
    string? _notReproducible;

    /// <summary>
    /// Whether a trial of <paramref name="layout"/> runs the isolation probe: a one-copy trial while the reference or the
    /// control is still missing, a trial with more copies once there is a reference to judge it against and the game
    /// replays the same from its seed.
    /// </summary>
    public bool Probes(WorkerLayout layout)
    {
        if (!_settings.ChecksIsolation) return false;
        if (layout.CopiesPerWorker > 1) return _alone is not null && _notReproducible is null;
        return _alone is null || !_controlled;
    }

    /// <summary><paramref name="result"/> with its <see cref="TrialResult.Isolation"/> set.</summary>
    public TrialResult Judge(TrialResult result)
    {
        if (result.Failed) return result;
        if (!_settings.ChecksIsolation) return result with { Isolation = IsolationVerdict.Unchecked };
        if (result.Layout.CopiesPerWorker == 1)
        {
            Control(result.Trace);
            return result with { Isolation = IsolationVerdict.Unchecked };
        }
        return result with { Isolation = Verdict(result) };
    }

    void Control(CopyTrace? trace)
    {
        if (trace is not { Complete: true }) return;
        if (_alone is null)
        {
            _alone = trace;
            return;
        }
        if (_controlled) return;
        _controlled = true;
        var differences = CopyIsolation.Divergences(_alone, trace, _settings.IsolationTolerance);
        if (differences.Count > 0)
            _notReproducible = $"one copy run twice with the same seed played differently ({differences[0].Describe()}), so the game does not replay the same from its seed";
    }

    IsolationVerdict Verdict(TrialResult result)
    {
        if (_notReproducible is not null) return IsolationVerdict.Inconclusive(_notReproducible);
        if (_alone is null) return IsolationVerdict.Inconclusive("no trial with one copy gave a trace to compare with");
        if (result.Trace is null) return IsolationVerdict.Inconclusive($"trial worker {TracedWorker} sent no trace");
        return CopyIsolation.Judge(_alone, result.Trace, result.Layout.CopiesPerWorker, _settings.IsolationTolerance);
    }
}
